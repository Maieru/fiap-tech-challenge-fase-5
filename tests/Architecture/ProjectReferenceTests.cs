using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace FIAP.X.Tests.Architecture;

public sealed class ProjectReferenceTests
{
    [Fact]
    public async Task Project_references_follow_layer_rules()
    {
        var assembly = typeof(ProjectReferenceTests).Assembly;
        var projectPath = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "ArchitectureProjectPath").Value;
        Assert.True(File.Exists(projectPath), $"Architecture project not found: '{projectPath}'.");

        var configuration = assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var references = await GetProjectReferencesAsync(projectPath, configuration);
        var allowedProjects = GetAllowedProjects(projectPath);
        var pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var forbiddenReferences = references.Except(allowedProjects, pathComparer).ToArray();
        var expected = allowedProjects.Length == 0
            ? "No project references are allowed."
            : $"Allowed project references: {string.Join(", ", allowedProjects.Select(Path.GetFileName))}.";

        Assert.True(forbiddenReferences.Length == 0,
            $"{Path.GetFileName(projectPath)} has forbidden project references:{Environment.NewLine}" +
            $"{string.Join(Environment.NewLine, forbiddenReferences)}{Environment.NewLine}{expected}");
    }

    private static string[] GetAllowedProjects(string projectPath)
    {
        var projectName = Path.GetFileNameWithoutExtension(projectPath);
        var separator = projectName.LastIndexOf('.');
        var layer = projectName[(separator + 1)..];

        string[] allowedLayers = layer switch
        {
            "Domain" => [],
            "Application" => ["Domain"],
            "Infrastructure" => ["Application", "Domain"],
            _ => throw new InvalidOperationException($"No architecture rule is defined for layer '{layer}'.")
        };

        var projectDirectory = Path.GetDirectoryName(projectPath)!;
        var allowedProjects = allowedLayers
            .Select(allowedLayer => $"{projectName[..separator]}.{allowedLayer}")
            .Select(allowedProject => Path.GetFullPath(Path.Combine(
                projectDirectory, "..", allowedProject, allowedProject + ".csproj")));

        if (layer == "Application")
        {
            string[] sharedProjects = ["FIAP.X.Shared.Results", "FIAP.X.Shared.Messaging"];
            allowedProjects = allowedProjects.Concat(sharedProjects.Select(sharedProject => Path.GetFullPath(Path.Combine(
                projectDirectory, "..", "..", "Shared", sharedProject, sharedProject + ".csproj"))));
        }

        return allowedProjects.Where(File.Exists).ToArray();
    }

    private static async Task<string[]> GetProjectReferencesAsync(string projectPath, string configuration)
    {
        var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(projectPath)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("msbuild");
        startInfo.ArgumentList.Add(projectPath);
        startInfo.ArgumentList.Add("-nologo");
        startInfo.ArgumentList.Add("-getItem:ProjectReference");
        startInfo.ArgumentList.Add($"-p:Configuration={configuration}");
        startInfo.Environment["DOTNET_NOLOGO"] = "1";
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start MSBuild.");
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            throw new TimeoutException($"MSBuild timed out while evaluating '{projectPath}'.");
        }

        var output = await outputTask;
        var error = await errorTask;
        Assert.True(process.ExitCode == 0, $"MSBuild failed for '{projectPath}':{Environment.NewLine}{output}{error}");

        using var json = JsonDocument.Parse(output);
        return json.RootElement.GetProperty("Items").GetProperty("ProjectReference")
            .EnumerateArray()
            .Select(reference => reference.GetProperty("FullPath").GetString()!)
            .ToArray();
    }
}
