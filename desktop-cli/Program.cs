using System;
using System.Threading;
using System.Threading.Tasks;

namespace AmpereDesktop;

public static class Program
{
    private static readonly TaskCompletionSource ShutdownSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static volatile int _shutdownRequested;

    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        LaunchOptions? options;
        try
        {
            options = LaunchOptions.Parse(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            Console.Error.WriteLine();
            PrintUsage();
            return 1;
        }

        if (options is null)
        {
            PrintUsage();
            return 0;
        }

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            if (Interlocked.Exchange(ref _shutdownRequested, 1) == 0)
            {
                Console.Error.WriteLine("\nShutdown requested…");
                ShutdownSignal.TrySetResult();
                cts.Cancel();
            }
        };

        using var engine = new Engine();
        engine.Log += line => Console.Error.WriteLine(line);

        try
        {
            await engine.StartAsync(new Launch(
                options.Server, options.Model, options.Devices,
                options.Context, options.Port)).WaitAsync(cts.Token);

            Console.Error.WriteLine("Engine ready. Type a message (Ctrl+C to quit).");

            while (true)
            {
                if (!Console.IsInputRedirected) Console.Error.Write("> ");
                Console.Out.Flush();

                var inputTask = Task.Run(() => Console.In.ReadLine());
                var shutdownTask = ShutdownSignal.Task;

                var completed = await Task.WhenAny(inputTask, shutdownTask);

                if (completed == shutdownTask)
                {
                    try { await shutdownTask; } catch (OperationCanceledException) { }
                    break;
                }

                var line = inputTask.Result;
                if (line is null) break;

                line = line.Trim();
                if (line.Length == 0) continue;
                if (line.Equals("/quit", StringComparison.OrdinalIgnoreCase) ||
                    line.Equals("/exit", StringComparison.OrdinalIgnoreCase))
                    break;

                try
                {
                    var reply = await engine.ChatAsync(line).WaitAsync(cts.Token);
                    Console.WriteLine(reply);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Chat error: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Graceful cancellation path
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Fatal: {ex.Message}");
            return 1;
        }
        finally
        {
            engine.Stop();
        }

        Console.Error.WriteLine("Stopped.");
        return 0;
    }

    private static void PrintUsage()
    {
        Console.WriteLine(
            "llamAmpere CLI — local LLM inference launcher\n" +
            "\n" +
            "Usage:\n" +
            "  llamAmpere.Cli --server <path> --model <path> [options]\n" +
            "\n" +
            "Required:\n" +
            "  --server <path>    Path to llama-server.exe\n" +
            "  --model <path>     Path to a .gguf model file\n" +
            "\n" +
            "Optional:\n" +
            "  --gpus <ids>       Comma-separated GPU indices (default: 0)\n" +
            "  --context <n>      Context window size, 512–1048576 (default: 32768)\n" +
            "  --port <n>         Server port, 1024–65535 (default: 8901)\n" +
            "\n" +
            "Examples:\n" +
            "  llamAmpere.Cli --server C:\\llama\\llama-server.exe --model C:\\models\\7b.gguf\n" +
            "  llamAmpere.Cli --server C:\\llama\\llama-server.exe --model C:\\models\\7b.gguf --gpus 0,1 --context 8192\n"
        );
    }
}
