using RemoteConsoleLib;
using System.Diagnostics;
using System.Net;

public static class Program
{
    public static void Main(string[] args)
    {
        if (Debugger.IsAttached)
        {
            args = new string[] { "127.0.0.1:30004", "test" };
        }

        if (args.Length != 2)
        {
            PrintHelp();
            return;
        }

        string addressPort = args[0];
        string password = args[1];

        string[] parts = addressPort.Split(':');
        if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out IPAddress ip) || !ushort.TryParse(parts[1], out ushort port))
        {
            PrintHelp();
            return;
        }

        Console.WriteLine($"Connecting to {ip}:{port} with password '{password}'...");

        Task t = MainAsync(parts[0], parts[1], password);
        t.Wait();
    }

    private static async Task MainAsync(string ip, string port, string password)
    {
        var disconnectTcs = new TaskCompletionSource<bool>();

        RconClient rconClient = new(new ClientOptions());
        rconClient.OnServerMessage += (m) => Console.WriteLine($"SERVER: {m}");
        rconClient.OnDisconnected += () => disconnectTcs.TrySetResult(true);

        rconClient.Start();

        try
        {
            await rconClient.Connect(ip, port, CancellationToken.None);
            Console.WriteLine("connected");
            await rconClient.Authenticate(password, CancellationToken.None);
            Console.WriteLine("authenticated");
        }
        catch (Exception ex)
        {
            Console.WriteLine("error: " + ex.Message);
            return;
        }

        while (true)
        {
            Console.Write("> ");
            Task<string> inputTask = Task.Run(() => Console.ReadLine());

            Task completed = await Task.WhenAny(inputTask, disconnectTcs.Task);

            if (completed == disconnectTcs.Task)
            {
                Console.WriteLine($"{Environment.NewLine}client disconnected: exiting");
                break;
            }

            string line = await inputTask;
            if (string.IsNullOrEmpty(line))
                continue;

            string result = null;

            try
            {
                result = await rconClient.ExecCommand(line, CancellationToken.None);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }

            Console.WriteLine(result);
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Usage: program.exe <ip:port> <password>");
        Console.WriteLine("Example: program.exe 127.0.0.1:30001 testpwd");
    }
}