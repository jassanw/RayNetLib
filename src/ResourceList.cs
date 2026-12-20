namespace RayNetLib;

internal sealed class ResourceList
{
    private readonly List<IDisposable> _items = [];

    internal void Add(IDisposable resource) => _items.Add(resource);

    internal void Remove(IDisposable resource)
    {
        int last = _items.Count - 1;
        if (last >= 0 && ReferenceEquals(_items[last], resource))
        {
            _items.RemoveAt(last);
        }
        else
        {
            _items.Remove(resource);
        }
    }

    internal void DisposeAll()
    {
        while (_items.Count != 0)
        {
            _items[^1].Dispose();
        }
    }
}
