using System;
using System.Diagnostics;
using System.IO;

using NUnit.Framework;

namespace Game.Tests.Engine;

/// <summary>
/// Runs the game headless in a check mode and returns its exit code and output. Godot comes from
/// <c>GODOT_BIN</c>, else <c>godot-mono</c> on the PATH; without it the test is ignored.
/// </summary>
public static class GodotRunner
{
    private const string BinaryVariable = "GODOT_BIN";
    private const string DefaultBinary = "godot-mono";
    private const int TimeoutMilliseconds = 120_000;

    public static (int ExitCode, string Output) Run(params string[] gameArguments)
    {
        var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable(BinaryVariable) ?? DefaultBinary)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("--headless");
        startInfo.ArgumentList.Add("--path");
        startInfo.ArgumentList.Add(FindGameDirectory());
        startInfo.ArgumentList.Add("--");
        foreach (var argument in gameArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Start(startInfo);
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(TimeoutMilliseconds))
        {
            process.Kill(true);
            Assert.Fail("Godot did not exit in time.");
        }

        return (process.ExitCode, output.Result + error.Result);
    }

    private static Process Start(ProcessStartInfo startInfo)
    {
        try
        {
            return Process.Start(startInfo) ?? throw new InvalidOperationException("Godot did not start.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Assert.Ignore($"Godot not found: set {BinaryVariable} or put {DefaultBinary} on the PATH.");
            throw;
        }
    }

    public static string FindGameDirectory()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory != null)
        {
            var game = Path.Combine(directory.FullName, "game");
            if (File.Exists(Path.Combine(game, "project.godot")))
            {
                return game;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("No game/project.godot above the test directory.");
    }
}
