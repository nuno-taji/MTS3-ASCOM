using System;
using System.Collections.Generic;
using MTS3.Core.Communication;

namespace MTS3.Ascom.Telescope.Tests.Infrastructure
{
    internal enum TransportOperationKind
    {
        Connect,
        Disconnect,
        Send,
        SendAndReadTerminated,
        SendAndReadSingleCharacter,
        SendAndReadSingleCharacterOrTerminated,
        Dispose
    }

    internal sealed class TransportOperation
    {
        internal TransportOperation(
            TransportOperationKind kind,
            string? command)
        {
            Kind = kind;
            Command = command;
        }

        internal TransportOperationKind Kind { get; }

        internal string? Command { get; }
    }

    internal sealed class ScriptedMountTransport : IMountTransport
    {
        private sealed class ScriptedStep
        {
            internal ScriptedStep(
                TransportOperationKind kind,
                string? command,
                object? result,
                Exception? exception)
            {
                Kind = kind;
                Command = command;
                Result = result;
                Exception = exception;
            }

            internal TransportOperationKind Kind { get; }

            internal string? Command { get; }

            internal object? Result { get; }

            internal Exception? Exception { get; }
        }

        private readonly Queue<ScriptedStep> steps =
            new Queue<ScriptedStep>();

        private readonly List<TransportOperation> operations =
            new List<TransportOperation>();

        private readonly List<string> commands =
            new List<string>();

        private bool isConnected;

        internal IReadOnlyList<TransportOperation> Operations => operations;

        internal IReadOnlyList<string> Commands => commands;

        internal int ConnectCallCount { get; private set; }

        internal int DisconnectCallCount { get; private set; }

        internal int DisposeCallCount { get; private set; }

        public bool IsConnected
        {
            get
            {
                IsConnectedReadCount++;
                return isConnected;
            }

            private set
            {
                isConnected = value;
            }
        }

        internal int IsConnectedReadCount { get; private set; }

        internal void EnqueueResult(
            TransportOperationKind kind,
            string? command,
            object? result = null)
        {
            steps.Enqueue(new ScriptedStep(
                kind,
                command,
                result,
                null));
        }

        internal void EnqueueException(
            TransportOperationKind kind,
            string? command,
            Exception exception)
        {
            steps.Enqueue(new ScriptedStep(
                kind,
                command,
                null,
                exception));
        }

        public void Connect()
        {
            ConnectCallCount++;
            ExecuteVoid(TransportOperationKind.Connect, null);
            IsConnected = true;
        }

        public void Disconnect()
        {
            DisconnectCallCount++;
            ExecuteVoid(TransportOperationKind.Disconnect, null);
            IsConnected = false;
        }

        public void Send(string command)
        {
            ExecuteVoid(TransportOperationKind.Send, command);
        }

        public string SendAndReadTerminated(
            string command,
            char terminator = '#')
        {
            return Execute<string>(
                TransportOperationKind.SendAndReadTerminated,
                command);
        }

        public char SendAndReadSingleCharacter(string command)
        {
            return Execute<char>(
                TransportOperationKind.SendAndReadSingleCharacter,
                command);
        }

        public string SendAndReadSingleCharacterOrTerminated(
            string command,
            char singleCharacterResponse,
            char terminator = '#')
        {
            return Execute<string>(
                TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                command);
        }

        public void Dispose()
        {
            DisposeCallCount++;
            operations.Add(new TransportOperation(
                TransportOperationKind.Dispose,
                null));
            IsConnected = false;
        }

        private void ExecuteVoid(
            TransportOperationKind kind,
            string? command)
        {
            ScriptedStep step = RecordAndDequeue(kind, command);

            if (step.Exception != null)
            {
                throw step.Exception;
            }

            if (step.Result != null)
            {
                throw new InvalidOperationException(
                    $"Scripted {kind} operation for '{command}' returned an " +
                    "unexpected value for a void operation.");
            }
        }

        private T Execute<T>(
            TransportOperationKind kind,
            string command)
        {
            ScriptedStep step = RecordAndDequeue(kind, command);

            if (step.Exception != null)
            {
                throw step.Exception;
            }

            if (!(step.Result is T result))
            {
                throw new InvalidOperationException(
                    $"Scripted {kind} operation for '{command}' returned " +
                    $"'{step.Result?.GetType().FullName ?? "null"}' instead of " +
                    $"'{typeof(T).FullName}'.");
            }

            return result;
        }

        private ScriptedStep RecordAndDequeue(
            TransportOperationKind kind,
            string? command)
        {
            operations.Add(new TransportOperation(kind, command));

            if (command != null)
            {
                commands.Add(command);
            }

            if (steps.Count == 0)
            {
                throw new InvalidOperationException(
                    $"No scripted response was queued for {kind} " +
                    $"operation '{command}'.");
            }

            ScriptedStep step = steps.Dequeue();

            if (step.Kind != kind ||
                !string.Equals(
                    step.Command,
                    command,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Expected scripted operation {step.Kind} " +
                    $"'{step.Command}', but received {kind} '{command}'.");
            }

            return step;
        }
    }
}
