using MTS3.Core.Communication;

namespace MTS3.Core.Tests;

internal sealed class FakeMountTransport : IMountTransport
{
    private readonly Queue<string> _terminatedResponses = new();
    private readonly Queue<char> _singleCharacterResponses = new();
    private readonly Queue<string> _singleCharacterOrTerminatedResponses = new();
    private readonly List<string> _sentCommands = new();

    private bool _disposed;

    public bool IsConnected { get; private set; }

    public IReadOnlyList<string> SentCommands => _sentCommands;

    public void QueueTerminatedResponse(string response)
    {
        _terminatedResponses.Enqueue(response);
    }

    public void QueueSingleCharacterResponse(char response)
    {
        _singleCharacterResponses.Enqueue(response);
    }

    public void QueueSingleCharacterOrTerminatedResponse(
    string response)
    {
        _singleCharacterOrTerminatedResponses.Enqueue(response);
    }

    public void Connect()
    {
        ThrowIfDisposed();

        IsConnected = true;
    }

    public void Disconnect()
    {
        if (_disposed)
        {
            return;
        }

        IsConnected = false;
    }

    public void Send(string command)
    {
        ThrowIfDisposed();
        ThrowIfNotConnected();

        _sentCommands.Add(command);
    }

    public string SendAndReadTerminated(
        string command,
        char terminator = '#')
    {
        ThrowIfDisposed();
        ThrowIfNotConnected();

        _sentCommands.Add(command);

        if (_terminatedResponses.Count == 0)
        {
            throw new InvalidOperationException(
                "テスト用の応答が登録されていません。");
        }

        return _terminatedResponses.Dequeue();
    }

    public char SendAndReadSingleCharacter(string command)
    {
        ThrowIfDisposed();
        ThrowIfNotConnected();

        _sentCommands.Add(command);

        if (_singleCharacterResponses.Count == 0)
        {
            throw new InvalidOperationException(
                "テスト用の1文字応答が登録されていません。");
        }

        return _singleCharacterResponses.Dequeue();
    }

    public string SendAndReadSingleCharacterOrTerminated(
    string command,
    char singleCharacterResponse,
    char terminator = '#')
    {
        ThrowIfDisposed();
        ThrowIfNotConnected();

        _sentCommands.Add(command);

        if (_singleCharacterOrTerminatedResponses.Count == 0)
        {
            throw new InvalidOperationException(
                "テスト用の混合形式応答が登録されていません。");
        }

        return _singleCharacterOrTerminatedResponses.Dequeue();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        IsConnected = false;
        _disposed = true;
    }

    private void ThrowIfNotConnected()
    {
        if (!IsConnected)
        {
            throw new InvalidOperationException(
                "テスト用通信が接続されていません。");
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(
                nameof(FakeMountTransport));
        }
    }
}