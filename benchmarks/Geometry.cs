#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs
#:package BenchmarkDotNet@0.15.8

using System.Numerics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using RayNetLib;

BenchmarkSwitcher.FromAssembly(typeof(PolygonBenchmarks).Assembly).Run(args);

[MemoryDiagnoser]
public class PolygonBenchmarks
{
    private readonly Vector2[] _vertices = [new(0, 0), new(8, 0), new(8, 8), new(0, 8)];
    private readonly Vector2 _point = new(2, 3);

    [Benchmark]
    public bool ContainsPoint() => Collision.ContainsPoint(_vertices, _point);
}
