using RayNetLib;
using System.Runtime.InteropServices;

public static class CallbackChecks
{
    public static void Headless()
    {
        bool canLog = OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64;
        string? message = null;
        int calls = 0;
        var handlers = new RayCallbacks
        {
            Log = canLog ? (level, text) =>
            {
                if (level == LogLevel.Warning)
                {
                    calls++;
                    message = text;
                }
            } : null,
            LoadData = name => name == "virtual.bin" ? [0, 44, 255] : null,
            SaveData = (name, bytes) => name == "virtual.bin" && bytes.SequenceEqual((ReadOnlySpan<byte>)[0, 44, 255]),
            LoadText = name => name == "virtual.txt" ? "hello ✓" : throw new IOException("bad path"),
            SaveText = (name, text) => name == "virtual.txt" && text == "hello ✓"
        };
        using (var registration = handlers.Register())
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (canLog)
            {
                RayLog.SetLevel(LogLevel.Info);
                RayLog.Write(LogLevel.Warning, "load 50% ✓ %s %n");
                if (calls != 1 || message != "load 50% ✓ %s %n")
                {
                    throw new Exception("Log format changed.");
                }
            }
            var data = Files.ReadAllBytes("virtual.bin");
            if (!data.AsSpan().SequenceEqual((ReadOnlySpan<byte>)[0, 44, 255]))
            {
                throw new Exception("Bad callback data.");
            }

            Files.WriteAllBytes("virtual.bin", data);
            var text = Files.ReadAllText("virtual.txt");
            if (text != "hello ✓")
            {
                throw new Exception("Bad callback text.");
            }

            Files.WriteAllText("virtual.txt", text);
            if (registration.LastError != null)
            {
                throw registration.LastError;
            }

            try { Files.ReadAllText("missing.txt"); }
            catch (IOException) { }
            if (registration.LastError is not IOException { Message: "bad path" })
            {
                throw new Exception("Callback failure escaped or was lost.");
            }
        }
        if (canLog)
        {
            RayLog.Write(LogLevel.Warning, "detached");
            if (calls != 1)
            {
                throw new Exception("Handler remained installed.");
            }
        }
        Console.WriteLine("File callbacks, handler failures and callback detachment passed.");
    }
}
