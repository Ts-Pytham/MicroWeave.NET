using System.Diagnostics;
using FluentAssertions;

namespace MicroWeave.Templates.IntegrationTests;

internal sealed class IsolatedDotnet(string directory, string cacheName, CancellationToken cancellationToken)
{
    public async Task RunAsync(string workingDirectory, params string[] arguments)
    {
        var result = await ExecuteAsync(workingDirectory, arguments);
        result.ExitCode.Should().Be(0, "{0} in {1} must succeed. Output:{2}{3}",
            string.Join(' ', arguments), workingDirectory, Environment.NewLine, result.Output);
    }

    public async Task<DotnetResult> ExecuteAsync(string workingDirectory, params string[] arguments)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        info.Environment["DOTNET_CLI_HOME"] = Path.Combine(directory, "dotnet-home");
        info.Environment["NUGET_PACKAGES"] = Path.Combine(directory, "nuget", cacheName);
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_GENERATE_ASPNET_CERTIFICATE"] = "false";
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        info.Environment["MICROWEAVE_EXPECTED_SERVICE"] = "billing-tools";
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException("Could not start .NET CLI.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
            return new DotnetResult(process.ExitCode, (await stdout) + Environment.NewLine + (await stderr));
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            await process.WaitForExitAsync();
            throw;
        }
    }
}
