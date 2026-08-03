using System;

namespace MTS3.Core.Communication;

public interface ISerialPortAdapter : IDisposable
{
    bool IsOpen { get; }

    int ReadTimeout { get; set; }

    void Open();

    void Close();

    void Write(string text);

    string ReadTo(string value);

    int ReadChar();

    void DiscardInBuffer();
}
