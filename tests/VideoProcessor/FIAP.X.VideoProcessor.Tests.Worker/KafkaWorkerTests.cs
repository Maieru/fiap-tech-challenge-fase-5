using Confluent.Kafka;
using FIAP.X.Shared.Messaging;
using FIAP.X.VideoProcessor.Application;
using FIAP.X.VideoProcessor.Infrastructure;
using FIAP.X.VideoProcessor.Worker;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;
using Xunit;
using Error = FIAP.X.Shared.Results.Error;
using ErrorCode = FIAP.X.Shared.Results.ErrorCode;

namespace FIAP.X.VideoProcessor.Tests.Worker;

public sealed class KafkaWorkerTests
{
    private static readonly string[] CompletedSteps = ["subscribe", "VideoProcessingStarted", "VideoProcessingCompleted", "commit", "close"];
    private static readonly string[] RejectedSteps = ["subscribe", "reject", "commit", "close"];
    private static readonly string[] FailedSteps = ["subscribe", "VideoProcessingStarted", "VideoProcessingFailed", "commit", "close"];
    private static readonly string[] UncommittedSteps = ["subscribe", "VideoProcessingStarted", "close"];

    [Fact]
    public async Task Commits_only_after_the_completion_event()
    {
        var command = NewCommand();
        var storage = new TestVideoStorage();
        using var cancellation = new CancellationTokenSource();
        var transport = new TestTransport(NewRecord(command), cancellation);

        var exitCode = await RunAsync(transport, storage, cancellation);

        Assert.Equal(0, exitCode);
        Assert.Equal(CompletedSteps, transport.Steps);
        var completed = Assert.IsType<VideoMessage<VideoProcessingCompleted>>(transport.Events[1]);
        Assert.Equal(command.VideoId, completed.VideoId);
        Assert.Equal(2, completed.Data.FrameCount);
        Assert.Equal(storage.UploadedKey, completed.Data.ZipPath);
    }

    [Fact]
    public async Task Sends_malformed_commands_to_the_dlq_before_committing()
    {
        var storage = new TestVideoStorage();
        using var cancellation = new CancellationTokenSource();
        var record = NewRecord(NewCommand());
        record.Message.Value = "{";
        var transport = new TestTransport(record, cancellation);

        var exitCode = await RunAsync(transport, storage, cancellation);

        Assert.Equal(0, exitCode);
        Assert.Equal(RejectedSteps, transport.Steps);
        Assert.Equal("Invalid command JSON.", transport.RejectedReason);
        Assert.Equal(0, storage.DownloadAttempts);
    }

    [Fact]
    public async Task Does_not_retry_a_missing_source_object()
    {
        var storage = new TestVideoStorage(_ => Error.NotFound("Private storage detail"));
        using var cancellation = new CancellationTokenSource();
        var transport = new TestTransport(NewRecord(NewCommand()), cancellation);

        var exitCode = await RunAsync(transport, storage, cancellation, maxAttempts: 3);

        Assert.Equal(0, exitCode);
        Assert.Equal(1, storage.DownloadAttempts);
        Assert.Null(storage.UploadedKey);
        Assert.Equal(FailedSteps, transport.Steps);
        var failed = Assert.IsType<VideoMessage<VideoProcessingFailed>>(transport.Events[1]);
        Assert.Equal(nameof(ErrorCode.NotFound), failed.Data.ErrorCode);
        Assert.Equal("The source video was not found.", failed.Data.Reason);
    }

    [Fact]
    public async Task Publishes_failure_after_exhausting_transient_retries()
    {
        var storage = new TestVideoStorage(_ => Error.InternalServerError("Storage unavailable"));
        using var cancellation = new CancellationTokenSource();
        var transport = new TestTransport(NewRecord(NewCommand()), cancellation);

        var exitCode = await RunAsync(transport, storage, cancellation, maxAttempts: 2);

        Assert.Equal(0, exitCode);
        Assert.Equal(2, storage.DownloadAttempts);
        var failed = Assert.IsType<VideoMessage<VideoProcessingFailed>>(transport.Events[1]);
        Assert.Equal(nameof(ErrorCode.InternalServerError), failed.Data.ErrorCode);
        Assert.Equal(FailedSteps, transport.Steps);
    }

    [Fact]
    public async Task Retries_a_transient_error_then_publishes_the_successful_result()
    {
        var storage = new TestVideoStorage(attempt => attempt == 1 ? Error.InternalServerError("Storage unavailable") : Error.None);
        using var cancellation = new CancellationTokenSource();
        var transport = new TestTransport(NewRecord(NewCommand()), cancellation);

        var exitCode = await RunAsync(transport, storage, cancellation, maxAttempts: 2);

        Assert.Equal(0, exitCode);
        Assert.Equal(2, storage.DownloadAttempts);
        Assert.Equal(CompletedSteps, transport.Steps);
    }

    [Fact]
    public async Task Leaves_the_command_uncommitted_when_kafka_rejects_the_completion_event()
    {
        var storage = new TestVideoStorage();
        using var cancellation = new CancellationTokenSource();
        var transport = new TestTransport(NewRecord(NewCommand()), cancellation) { FailOnCompletion = true };

        var exitCode = await RunAsync(transport, storage, cancellation);

        Assert.Equal(1, exitCode);
        Assert.Equal(UncommittedSteps, transport.Steps);
        Assert.NotNull(storage.UploadedKey);
    }

    private static VideoMessage<ProcessVideo> NewCommand() =>
        VideoMessage<ProcessVideo>.Create(Guid.NewGuid(), new("uploads/video.mp4", DateTimeOffset.UtcNow));

    private static ConsumeResult<string, string> NewRecord(VideoMessage<ProcessVideo> command) => new()
    {
        Topic = VideoTopics.Commands,
        Partition = 0,
        Offset = 3,
        Message = new Message<string, string>
        {
            Key = command.VideoId.ToString("D"),
            Value = JsonSerializer.Serialize(command, JsonSerializerOptions.Web)
        }
    };

    private static async Task<int> RunAsync(TestTransport transport, TestVideoStorage storage, CancellationTokenSource cancellation, int maxAttempts = 1)
    {
        using var lifetime = new TestApplicationLifetime();
        var processor = new TestVideoProcessor(async (_, archive, token) =>
        {
            await File.WriteAllTextAsync(archive, "test archive", token);
            return FIAP.X.Shared.Results.Result<VideoProcessingResult>.Success(new(archive, 2));
        });
        using var worker = new KafkaWorker(transport, new ProcessVideoJob(storage, processor), new KafkaJobSettings(5, maxAttempts),
            lifetime, NullLogger<KafkaWorker>.Instance);
        await worker.StartAsync(cancellation.Token);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(8));
        return worker.ExitCode;
    }

    private sealed class TestTransport(ConsumeResult<string, string> record, CancellationTokenSource cancellation) : IKafkaVideoTransport
    {
        private bool _hasRead;
        public List<string> Steps { get; } = [];
        public List<object> Events { get; } = [];
        public bool FailOnCompletion { get; init; }
        public string? RejectedReason { get; private set; }

        public void Subscribe() => Steps.Add("subscribe");

        public ConsumeResult<string, string> Read(CancellationToken cancellationToken)
        {
            if (_hasRead)
            {
                cancellation.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
                throw new InvalidOperationException("The worker did not observe cancellation.");
            }

            _hasRead = true;
            return record;
        }

        public void Commit(ConsumeResult<string, string> consumed)
        {
            Assert.Same(record, consumed);
            Steps.Add("commit");
        }

        public void Close() => Steps.Add("close");

        public Task PublishEventAsync<T>(VideoMessage<T> message, CancellationToken cancellationToken)
        {
            if (FailOnCompletion && message.Data is VideoProcessingCompleted)
                return Task.FromException(new InvalidOperationException("Kafka refused the completion event."));

            Events.Add(message);
            Steps.Add(message.Type);
            return Task.CompletedTask;
        }

        public Task RejectAsync(ConsumeResult<string, string> rejected, string reason, CancellationToken cancellationToken)
        {
            Assert.Same(record, rejected);
            RejectedReason = reason;
            Steps.Add("reject");
            return Task.CompletedTask;
        }
    }

    private sealed class TestVideoStorage(Func<int, Error>? getDownloadError = null) : IVideoObjectStorage
    {
        public int DownloadAttempts { get; private set; }
        public string? UploadedKey { get; private set; }

        public async Task<Error> DownloadAsync(string key, string localPath, CancellationToken cancellationToken)
        {
            DownloadAttempts++;
            var result = getDownloadError?.Invoke(DownloadAttempts) ?? Error.None;
            if (result.Code == ErrorCode.None)
                await File.WriteAllTextAsync(localPath, "test video", cancellationToken);

            return result;
        }

        public Task<Error> UploadArchiveAsync(string sourceKey, string key, string localPath, CancellationToken cancellationToken)
        {
            Assert.True(File.Exists(localPath));
            UploadedKey = key;
            return Task.FromResult(Error.None);
        }
    }
}
