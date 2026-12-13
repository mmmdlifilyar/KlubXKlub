namespace FootballTrivia.Application.Abstractions;

public interface IGameStateStore
{
    bool TryAdd<T>(string key, T value) where T : class;
    T GetOrAdd<T>(string key, Func<T> factory) where T : class;
    T? Get<T>(string key) where T : class;
    IReadOnlyList<T> GetAll<T>() where T : class;
    bool Remove<T>(string key, out T? value) where T : class;
}
