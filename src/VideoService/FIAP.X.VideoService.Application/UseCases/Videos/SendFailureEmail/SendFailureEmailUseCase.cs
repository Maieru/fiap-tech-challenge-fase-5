using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Domain.Entities;

namespace FIAP.X.VideoService.Application.UseCases.Videos.SendFailureEmail;

public sealed class SendFailureEmailUseCase(IEmailService emailService) : ISendFailureEmailUseCase
{
    public async Task<Result<SendFailureEmailResponse>> ExecuteAsync(SendFailureEmailCommand command, CancellationToken cancellationToken = default)
    {
        var video = command.Video;
        var recipient = video.FailureEmailRecipient;
        if (recipient is null || !Video.IsValidEmail(recipient))
            return Result<SendFailureEmailResponse>.Failure(Error.Conflict("This video has no eligible failure notification."));

        var reason = video.Processing.FailureReason switch
        {
            "The source video was not found." => "O arquivo original não foi encontrado.",
            "Could not extract frames from the video." => "Não foi possível extrair as imagens do vídeo.",
            _ => "Ocorreu um erro durante o processamento."
        };

        const string subject = "FIAP X | Falha no processamento do vídeo";
        var body = $"""
            Não foi possível processar o vídeo “{video.OriginalName}”.

            {reason}

            Verifique se o arquivo abre no seu dispositivo e envie o vídeo novamente pelo FIAP X.
            Você pode consultar os detalhes no Histórico.

            Identificador do vídeo: {video.Id:D}
            """;

        await emailService.SendAsync(recipient, subject, body, cancellationToken);
        return Result<SendFailureEmailResponse>.Success(new SendFailureEmailResponse(video.Id));
    }
}