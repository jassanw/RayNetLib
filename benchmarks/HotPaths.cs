#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs
#:package BenchmarkDotNet@0.15.8

using System.Numerics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using RayNetLib;

BenchmarkSwitcher.FromAssembly(typeof(HotPaths).Assembly).Run(args);

[MemoryDiagnoser]
public class HotPaths
{
    private readonly Camera2D _camera = new(new(200, 120), new(20, 75), 35, 1.25f);
    private readonly Color[] _pixels = new Color[64 * 64];
    private readonly byte[] _bytes = new byte[4096];
    private NativeBuffer _buffer = null!;
    private Image _image = null!;

    [GlobalSetup]
    public void Setup()
    {
        _image = Image.Solid(64, 64, Color.White);
        _buffer = new NativeBuffer(_bytes.Length);
        _buffer.Edit(static bytes => bytes.Fill(17));
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _image.Dispose();
        _buffer.Dispose();
    }

    [Benchmark]
    public Vector2 CameraTransform() => _camera.WorldToScreen(new(4, 6));

    [Benchmark]
    public Color CopyPixels()
    {
        _image.CopyColorsTo(_pixels);
        return _pixels[^1];
    }

    [Benchmark]
    public byte CopyBuffer()
    {
        _buffer.CopyTo(_bytes);
        return _bytes[^1];
    }

    [Benchmark]
    public int Utf8Length() => Text.ByteCount("Level 3 • 250");
}
