namespace StateMaker.UITests.Infrastructure;

/// <summary>
/// A list that other threads add to during a test. <see cref="Count"/> marks a moment, and
/// <see cref="Since"/> returns what was added after it.
/// </summary>
public sealed class RecordedEntries<T>
{
    private readonly object _lock = new();
    private readonly List<T> _entries = new();

    public int Count
    {
        get { lock (_lock) { return _entries.Count; } }
    }

    public void Add(T entry)
    {
        lock (_lock)
        {
            _entries.Add(entry);
        }
    }

    /// <summary>Returns the entries added since <see cref="Count"/> had the given value.</summary>
    public IReadOnlyList<T> Since(int count)
    {
        lock (_lock)
        {
            return _entries.Skip(count).ToList();
        }
    }
}
