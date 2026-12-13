using System.Collections.Concurrent;
using FootballTrivia.Application.Abstractions;

namespace FootballTrivia.Infrastructure.Games;

public sealed class GameStateStore : IGameStateStore
{
    private readonly ConcurrentDictionary<string, object> _items = new(StringComparer.Ordinal);

    public bool TryAdd<T>(string key, T value) where T : class => _items.TryAdd(key, value);
    public T GetOrAdd<T>(string key, Func<T> factory) where T : class => (T)_items.GetOrAdd(key, _ => factory());
    public T? Get<T>(string key) where T : class => _items.TryGetValue(key, out var value) ? value as T : null;
    public IReadOnlyList<T> GetAll<T>() where T : class => _items.Values.OfType<T>().ToArray();

    public bool Remove<T>(string key, out T? value) where T : class
    {
        if (_items.TryRemove(key, out var removed) && removed is T typed)
        {
            value = typed;
            return true;
        }
        value = null;
        return false;
    }
}
