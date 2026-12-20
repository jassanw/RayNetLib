using System.Numerics;
using RayNetLib;

public static class AnimationChecks
{
    public static void Windowed(Window window)
    {
        var directory = Directory.CreateTempSubdirectory("RayNetLib-animation-");
        var path = Path.Join(directory.FullName, "triangle.iqm");
        try
        {
            WriteTriangle(path);
            using var model = window.LoadModel(path);
            using var clips = window.LoadAnimations(path);
            if (model.BoneCount != 1 || clips.Count != 1 || clips.Frames(0) != 2 || !clips.Matches(model, 0))
            {
                throw new Exception("Unexpected IQM structure.");
            }

            model.Animate(clips, 0, 1);
            CheckTranslation(model, 2);
            model.Blend(clips, 0, 0, 0, 1, 0.5f);
            CheckTranslation(model, 1);
            clips.Dispose();
            try
            {
                model.Animate(clips, 0, 0);
                throw new Exception("Used a released animation.");
            }
            catch (ObjectDisposedException) { }
            Console.WriteLine("IQM pose and blended animation passed.");
        }
        finally { File.Delete(path); directory.Delete(); }
    }

    private static void CheckTranslation(Model model, float expected)
    {
        var delta = Vector3.Distance(model.GetBoneMatrix(0).Translation, new(expected, 0, 0));
        if (!(delta < 0.001f))
        {
            throw new Exception($"Unexpected bone translation delta: {delta}.");
        }
    }

    // IQM v2 with one fully weighted triangle and a root joint moving two units along X.
    private static void WriteTriangle(string path)
    {
        using var writer = new BinaryWriter(File.Create(path));
        void Ints(params int[] values)
        {
            foreach (int value in values)
            {
                writer.Write(value);
            }
        }
        void Floats(params float[] values)
        {
            foreach (float value in values)
            {
                writer.Write(value);
            }
        }

        writer.Write("INTERQUAKEMODEL\0"u8);
        Ints(2, 668, 0, 128, 124, 1, 252, 5, 3, 276, 1, 496, 0,
            1, 508, 1, 556, 1, 644, 2, 1, 664, 0, 0, 0, 0, 0);
        writer.Write("move"u8);
        writer.Write(new byte[124]);
        Ints(0, 0, 0, 3, 0, 1);
        Ints(0, 0, 7, 3, 376, 1, 0, 7, 2, 412, 2, 0, 7, 3, 436,
            4, 0, 1, 4, 472, 5, 0, 1, 4, 484);
        Floats(0, 0, 0, 1, 0, 0, 0, 1, 0);
        Floats(0, 0, 1, 0, 0, 1);
        Floats(0, 0, 1, 0, 0, 1, 0, 0, 1);
        Ints(0, 0, 0, 255, 255, 255);
        Ints(0, 1, 2);
        Ints(0, -1);
        Floats(0, 0, 0, 0, 0, 0, 1, 1, 1, 1);
        Ints(-1, 1);
        Floats(0, 0, 0, 0, 0, 0, 1, 1, 1, 1);
        Floats(1, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        Ints(0, 0, 2);
        writer.Write(24f);
        writer.Write(0);
        writer.Write((ushort)0);
        writer.Write((ushort)2);
        if (writer.BaseStream.Length != 668)
        {
            throw new Exception("Incorrect IQM fixture offsets.");
        }
    }
}
