using RayNetLib;

public static class EventChecks
{
    public static void Windowed(Window window)
    {
        using var events = new EventList(window);
        try
        {
            events.Add(new(0, EventKind.KeyDown, -1));
            throw new Exception("Accepted an invalid key index.");
        }
        catch (ArgumentOutOfRangeException) { }
        if (events.Count != 0)
        {
            throw new Exception("Failed event was appended.");
        }

        events.Add(new(0, EventKind.KeyDown, (int)Key.A));
        events.Add(new(1, EventKind.KeyUp, (int)Key.A));
        var path = Path.Join(Path.GetTempPath(), $"{Guid.NewGuid():N}.rae");
        try
        {
            events.Export(path);
            using var loaded = EventList.Load(window, path);
            if (loaded.Count != 2 || events[1] != loaded[1])
            {
                throw new Exception("Event round-trip failed.");
            }

            window.Play(loaded[0]);
            if (!window.IsKeyDown(Key.A))
            {
                throw new Exception("Key down failed.");
            }

            window.Play(loaded[1]);
            if (window.IsKeyDown(Key.A))
            {
                throw new Exception("Key up failed.");
            }

            loaded.StartRecording();
            using (window.BeginFrame(Color.Black)) { }
            loaded.StopRecording();
        }
        finally { File.Delete(path); }

        try
        {
            window.OpenUrl(new Uri("file:///invalid"));
            throw new Exception("Local URL accepted.");
        }
        catch (ArgumentException) { }
        Console.WriteLine("Automation round-trip and key replay passed.");
    }
}
