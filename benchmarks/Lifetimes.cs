#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ../src/ResourceList.cs

using System.Diagnostics;
using RayNetLib;

const int count = 8192;
var owner = new Owner();
var items = Enumerable.Range(0, count).Select(i => new Item(owner, i)).ToArray();
foreach (var fast in new[] { false, true })
{
    owner.Fast = fast;
    owner.Order.Clear();
    foreach (var item in items)
    {
        owner.Add(item);
    }

    items[1].Dispose();
    items[1].Dispose();
    owner.Close();
    if (owner.Order.Count != count || owner.Order[0] != 1 ||
        !owner.Order.Skip(1).SequenceEqual(Enumerable.Range(0, count).Reverse().Where(i => i != 1)))
    {
        throw new Exception("Cleanup order changed.");
    }
}
for (int round = 0; round <= 6; round++)
{
    for (int turn = 0; turn < 2; turn++)
    {
        owner.Fast = (round + turn) % 2 == 0;
        owner.Order.Clear();
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        foreach (var item in items)
        {
            owner.Add(item);
        }

        owner.Close();
        long end = Stopwatch.GetTimestamp();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (allocated != 0 || owner.Order.Count != count)
        {
            throw new Exception("Unexpected allocations or count.");
        }

        for (int i = 0; i < count; i++)
        {
            if (owner.Order[i] != count - i - 1)
            {
                throw new Exception("Cleanup order changed.");
            }
        }

        if (round > 0)
        {
            Console.WriteLine($"resources,{round},{(owner.Fast ? "tail" : "search")},{count},{allocated},{Stopwatch.GetElapsedTime(start, end).TotalMicroseconds:F2}");
        }
    }
}

sealed class Item(Owner owner, int index) : IDisposable
{
    public bool Live;
    public void Dispose()
    {
        if (!Live)
        {
            return;
        }

        Live = false;
        owner.Remove(this);
        owner.Order.Add(index);
    }
}

sealed class Owner
{
    readonly List<IDisposable> _old = [];
    readonly ResourceList _current = new();
    public readonly List<int> Order = [];
    public bool Fast;

    public void Add(Item item)
    {
        item.Live = true;
        if (Fast)
        {
            _current.Add(item);
        }
        else
        {
            _old.Add(item);
        }
    }

    public void Remove(Item item)
    {
        if (Fast)
        {
            _current.Remove(item);
        }
        else
        {
            _old.Remove(item);
        }
    }

    public void Close()
    {
        if (Fast)
        {
            _current.DisposeAll();
        }
        else
        {
            while (_old.Count > 0)
            {
                _old[^1].Dispose();
            }
        }
    }
}
