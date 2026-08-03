using MTS3.Core.Communication;

namespace MTS3.Core.Tests;

internal sealed class FakeSerialPortAdapter : ISerialPortAdapter
{
    private readonly Queue<Func<string>> _readToResults = new();
    private readonly Queue<Func<int>> _readCharResults = new();
    private readonly Queue<Exception> _writeExceptions = new();
    private readonly List<string> _writtenTexts = new();

    private bool _disposed;

    public bool IsOpen { get; private set; }

    public int ReadTimeout { get; set; } = 2000;

    public IReadOnlyList<string> WrittenTexts => _writtenTexts;

    public int ReadToCallCount { get; private set; }

    public int ReadCharCallCount { get; private set; }

    public int WriteCallCount { get; private set; }

    public int DiscardInBufferCallCount { get; private set; }

    public void QueueReadToResponse(string response)
    {
        _readToResults.Enqueue(() => response);
    }

    public void QueueReadToException(Exception exception)
    {
        _readToResults.Enqueue(() => throw exception);
    }

    public void QueueReadCharResponse(int response)
    {
        _readCharResults.Enqueue(() => response);
    }

    public void QueueReadCharException(Exception exception)
    {
        _readCharResults.Enqueue(() => throw exception);
    }

    public void QueueWriteException(Exception exception)
    {
        _writeExceptions.Enqueue(exception);
    }

    public void Open()
    {
        ThrowIfDisposed();
        IsOpen = true;
    }

    public void Close()
    {
        if (_disposed)
        {
            return;
        }

        IsOpen = false;
    }

    public void Write(string text)
    {
        ThrowIfDisposed();
        ThrowIfNotOpen();

        WriteCallCount++;

        if (_writeExceptions.Count > 0)
        {
            throw _writeExceptions.Dequeue();
        }

        _writtenTexts.Add(text);
    }

    public string ReadTo(string value)
    {
        ThrowIfDisposed();
        ThrowIfNotOpen();

        ReadToCallCount++;

        if (_readToResults.Count == 0)
        {
            throw new InvalidOperationException(
                "テスト用のReadTo結果が登録されていません。");
        }

        return _readToResults.Dequeue()();
    }

    public int ReadChar()
    {
        ThrowIfDisposed();
        ThrowIfNotOpen();

        ReadCharCallCount++;

        if (_readCharResults.Count == 0)
        {
            throw new InvalidOperationException(
                "テスト用のReadChar結果が登録されていません。");
        }

        return _readCharResults.Dequeue()();
    }

    public void DiscardInBuffer()
    {
        ThrowIfDisposed();
        ThrowIfNotOpen();

        DiscardInBufferCallCount++;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        IsOpen = false;
        _disposed = true;
    }

    private void ThrowIfNotOpen()
    {
        if (!IsOpen)
        {
            throw new InvalidOperationException(
                "テスト用シリアルポートが開かれていません。");
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(
                nameof(FakeSerialPortAdapter));
        }
    }
}
