namespace MTS3.Core.Communication;

public interface IMountTransport : IDisposable
{
    bool IsConnected { get; }

    void Connect();

    void Disconnect();

    void Send(string command);

    string SendAndReadTerminated(
        string command,
        char terminator = '#');

    char SendAndReadSingleCharacter(string command);

    string SendAndReadSingleCharacterOrTerminated(
        string command,
        char singleCharacterResponse,
        char terminator = '#');
}