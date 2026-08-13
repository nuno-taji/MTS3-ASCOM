using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.Protocol;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests.Infrastructure
{
    internal static class TelescopeHardwareMembers
    {
        internal const string ComPort = "comPort";
        internal const string ConnectedState = "connectedState";
        internal const string Protocol = "protocol";
        internal const string Transport = "transport";
        internal const string UniqueIds = "uniqueIds";
        internal const string TraceLogger = "tl";

        internal const string SlewTrackingState = "slewTrackingState";
        internal const string HasPreviousSlewCoordinates = "hasPreviousSlewCoordinates";
        internal const string PreviousSlewRightAscension = "previousSlewRightAscension";
        internal const string PreviousSlewDeclination = "previousSlewDeclination";
        internal const string SlewTargetRightAscension = "slewTargetRightAscension";
        internal const string SlewTargetDeclination = "slewTargetDeclination";
        internal const string SlewStartedUtc = "slewStartedUtc";
        internal const string LastSlewMotionUtc = "lastSlewMotionUtc";
        internal const string SlewStoppingStartedUtc = "slewStoppingStartedUtc";

        internal const string MoveAxisState = "moveAxisState";
        internal const string MoveAxisOwnerUniqueId = "moveAxisOwnerUniqueId";
        internal const string HasPreviousMoveAxisCoordinates = "hasPreviousMoveAxisCoordinates";
        internal const string PreviousMoveAxisRightAscension = "previousMoveAxisRightAscension";
        internal const string PreviousMoveAxisDeclination = "previousMoveAxisDeclination";
        internal const string MoveAxisStartedUtc = "moveAxisStartedUtc";
        internal const string HasMoveAxisMotionStarted = "hasMoveAxisMotionStarted";
        internal const string LastMoveAxisMotionUtc = "lastMoveAxisMotionUtc";
        internal const string MoveAxisStoppingStartedUtc = "moveAxisStoppingStartedUtc";
    }

    internal static class StatusSnapshotMembers
    {
        internal const string CapturedUtc = "CapturedUtc";
        internal const string ConnectedAscomClientCount = "ConnectedAscomClientCount";
        internal const string ConfiguredComPort = "ConfiguredComPort";
        internal const string CachedHardwareConnected = "CachedHardwareConnected";
        internal const string GotoState = "GotoState";
        internal const string MoveAxisState = "MoveAxisState";
        internal const string IsCachedMotionActive = "IsCachedMotionActive";
    }

    internal sealed class DriverReflection
    {
        internal const string DriverProgId = "ASCOM.MtsMTS3Telescope.Telescope";

        private const string TelescopeTypeName =
            "ASCOM.MtsMTS3Telescope.Telescope.Telescope";

        private const string TelescopeHardwareTypeName =
            "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware";

        private const string ServerTypeName = "ASCOM.LocalServer.Server";
        private const string SupportStateProviderTypeName =
            "ASCOM.LocalServer.Support.SupportStateProvider";
        private const string StatusSnapshotTypeName =
            "ASCOM.LocalServer.Support.StatusSnapshot";
        private const string LatestWinsStatusPublisherTypeName =
            "ASCOM.LocalServer.Support.LatestWinsStatusPublisher";
        private const string StatusWireMessageTypeName =
            "ASCOM.LocalServer.Support.StatusWireMessage";
        private const string StatusWireCodecTypeName =
            "ASCOM.LocalServer.Support.StatusWireCodec";
        private const string NamedPipeStatusTransportTypeName =
            "ASCOM.LocalServer.Support.NamedPipeStatusTransport";
        private const string TelescopeAxesAssemblyName = "ASCOM.DeviceInterfaces";
        private const string TelescopeAxesTypeName =
            "ASCOM.DeviceInterface.TelescopeAxes";
        private const string TelescopeDriverProgIdFieldName = "DriverProgId";
        private const string TelescopeDriverDescriptionFieldName = "DriverDescription";
        private const string ServerObjectCountPropertyName = "ObjectCount";
        private const string TraceLoggerEnabledPropertyName = "Enabled";
        private const string SlewTrackingStateTypeName = "SlewTrackingState";

        private const BindingFlags StaticMemberFlags =
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.Static;

        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.Instance;

        private DriverReflection(
            Assembly driverAssembly,
            Type telescopeType,
            Type telescopeHardwareType,
            Type serverType,
            Type supportStateProviderType,
            Type statusSnapshotType,
            Type latestWinsStatusPublisherType,
            Type statusWireMessageType,
            Type statusWireCodecType,
            Type namedPipeStatusTransportType)
        {
            DriverAssembly = driverAssembly;
            TelescopeType = telescopeType;
            TelescopeHardwareType = telescopeHardwareType;
            ServerType = serverType;
            SupportStateProviderType = supportStateProviderType;
            StatusSnapshotType = statusSnapshotType;
            LatestWinsStatusPublisherType = latestWinsStatusPublisherType;
            StatusWireMessageType = statusWireMessageType;
            StatusWireCodecType = statusWireCodecType;
            NamedPipeStatusTransportType = namedPipeStatusTransportType;
        }

        internal Assembly DriverAssembly { get; }

        private Type TelescopeType { get; }

        private Type TelescopeHardwareType { get; }

        private Type ServerType { get; }

        private Type SupportStateProviderType { get; }

        internal Type StatusSnapshotType { get; }

        internal Type LatestWinsStatusPublisherType { get; }

        private Type StatusWireMessageType { get; }

        private Type StatusWireCodecType { get; }

        internal Type NamedPipeStatusTransportType { get; }

        internal static DriverReflection Load()
        {
            Assembly driverAssembly =
                typeof(global::ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                    .Assembly;

            return new DriverReflection(
                driverAssembly,
                RequireType(driverAssembly, TelescopeTypeName),
                RequireType(driverAssembly, TelescopeHardwareTypeName),
                RequireType(driverAssembly, ServerTypeName),
                RequireType(driverAssembly, SupportStateProviderTypeName),
                RequireType(driverAssembly, StatusSnapshotTypeName),
                RequireType(driverAssembly, LatestWinsStatusPublisherTypeName),
                RequireType(driverAssembly, StatusWireMessageTypeName),
                RequireType(driverAssembly, StatusWireCodecTypeName),
                RequireType(driverAssembly, NamedPipeStatusTransportTypeName));
        }

        internal IReadOnlyList<Assembly> LoadAscomDependencies()
        {
            AssemblyName[] references = DriverAssembly
                .GetReferencedAssemblies()
                .Where(reference =>
                    reference.Name != null &&
                    reference.Name.StartsWith(
                        "ASCOM.",
                        StringComparison.OrdinalIgnoreCase))
                .ToArray();

            var loadedAssemblies = new List<Assembly>(references.Length);

            foreach (AssemblyName reference in references)
            {
                loadedAssemblies.Add(Assembly.Load(reference));
            }

            return loadedAssemblies;
        }

        internal bool InvokeClassFactoryStartupTransaction(
            IEnumerable intendedFactories,
            Func<object, bool> registerFactory,
            Func<bool> resumeClassObjects,
            Func<bool> rollbackClassFactories)
        {
            return ReadValue<bool>(
                InvokeServerMethod(
                    "ExecuteClassFactoryStartupTransaction",
                    new[]
                    {
                        typeof(IEnumerable),
                        typeof(Func<object, bool>),
                        typeof(Func<bool>),
                        typeof(Func<bool>)
                    },
                    intendedFactories,
                    registerFactory,
                    resumeClassObjects,
                    rollbackClassFactories),
                "return value from Server.ExecuteClassFactoryStartupTransaction");
        }

        internal bool InvokeClassFactoryRollback(
            IEnumerable ownedFactories,
            Func<bool> suspendClassObjects,
            Func<object, bool> revokeClassFactory,
            Action clearOwnedFactories)
        {
            return ReadValue<bool>(
                InvokeServerMethod(
                    "ExecuteClassFactoryRollback",
                    new[]
                    {
                        typeof(IEnumerable),
                        typeof(Func<bool>),
                        typeof(Func<object, bool>),
                        typeof(Action)
                    },
                    ownedFactories,
                    suspendClassObjects,
                    revokeClassFactory,
                    clearOwnedFactories),
                "return value from Server.ExecuteClassFactoryRollback");
        }

        internal void InitializeTelescopeHardware()
        {
            RuntimeHelpers.RunClassConstructor(
                TelescopeHardwareType.TypeHandle);
        }

        internal object? ReadTelescopeDriverProgId()
        {
            return ReadStaticField(
                TelescopeType,
                TelescopeDriverProgIdFieldName);
        }

        internal void WriteTelescopeDriverProgId(object? value)
        {
            WriteStaticField(
                TelescopeType,
                TelescopeDriverProgIdFieldName,
                value);
        }

        internal object? ReadTelescopeDriverDescription()
        {
            return ReadStaticField(
                TelescopeType,
                TelescopeDriverDescriptionFieldName);
        }

        internal void WriteTelescopeDriverDescription(object? value)
        {
            WriteStaticField(
                TelescopeType,
                TelescopeDriverDescriptionFieldName,
                value);
        }

        internal int ReadServerObjectCount()
        {
            PropertyInfo property = RequireProperty(
                ServerType,
                ServerObjectCountPropertyName,
                StaticMemberFlags);

            return ReadValue<int>(
                property.GetValue(null, null),
                $"property '{ServerType.FullName}.{property.Name}'");
        }

        internal T ReadHardwareField<T>(string fieldName)
        {
            return ReadValue<T>(
                ReadStaticField(TelescopeHardwareType, fieldName),
                $"field '{TelescopeHardwareType.FullName}.{fieldName}'");
        }

        internal void WriteHardwareField(
            string fieldName,
            object? value)
        {
            WriteStaticField(
                TelescopeHardwareType,
                fieldName,
                value);
        }

        internal bool ReadTraceLoggerEnabled()
        {
            object traceLogger = ReadHardwareField<object>(
                TelescopeHardwareMembers.TraceLogger);

            PropertyInfo property = RequireProperty(
                traceLogger.GetType(),
                TraceLoggerEnabledPropertyName,
                InstanceMemberFlags);

            return ReadValue<bool>(
                property.GetValue(traceLogger, null),
                $"property '{traceLogger.GetType().FullName}.{property.Name}'");
        }

        internal void WriteTraceLoggerEnabled(bool enabled)
        {
            object traceLogger = ReadHardwareField<object>(
                TelescopeHardwareMembers.TraceLogger);

            PropertyInfo property = RequireProperty(
                traceLogger.GetType(),
                TraceLoggerEnabledPropertyName,
                InstanceMemberFlags);

            property.SetValue(traceLogger, enabled, null);
        }

        internal object CaptureSupportStatus()
        {
            object? provider = Activator.CreateInstance(
                SupportStateProviderType,
                true);

            if (provider == null)
            {
                throw new XunitException(
                    $"Could not create '{SupportStateProviderType.FullName}'.");
            }

            MethodInfo method = RequireInstanceMethod(
                SupportStateProviderType,
                "CaptureStatus",
                Type.EmptyTypes);

            try
            {
                object? snapshot = method.Invoke(provider, null);

                if (snapshot == null ||
                    !StatusSnapshotType.IsInstanceOfType(snapshot))
                {
                    throw new XunitException(
                        $"'{SupportStateProviderType.FullName}.{method.Name}' " +
                        $"did not return '{StatusSnapshotType.FullName}'.");
                }

                return snapshot;
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        internal T ReadStatusSnapshotProperty<T>(
            object snapshot,
            string propertyName)
        {
            if (!StatusSnapshotType.IsInstanceOfType(snapshot))
            {
                throw new XunitException(
                    $"Expected an instance of '{StatusSnapshotType.FullName}', " +
                    $"but received '{snapshot?.GetType().FullName ?? "null"}'.");
            }

            PropertyInfo property = RequireProperty(
                StatusSnapshotType,
                propertyName,
                InstanceMemberFlags);

            return ReadValue<T>(
                property.GetValue(snapshot, null),
                $"property '{StatusSnapshotType.FullName}.{property.Name}'");
        }

        internal object CreateStatusSnapshot(int marker)
        {
            return CreateStatusSnapshot(
                new DateTime(2026, 1, 1).AddTicks(marker),
                marker,
                $"COM_TEST_STATUS_{marker}",
                false,
                "Idle",
                "Idle");
        }

        internal object CreateStatusSnapshot(
            DateTime capturedUtc,
            int connectedAscomClientCount,
            string? configuredComPort,
            bool cachedHardwareConnected,
            string gotoState,
            string moveAxisState)
        {
            ConstructorInfo constructor = StatusSnapshotType
                .GetConstructors(InstanceMemberFlags)
                .Single();

            ParameterInfo[] parameters = constructor.GetParameters();

            return constructor.Invoke(new object?[]
            {
                capturedUtc,
                connectedAscomClientCount,
                configuredComPort,
                cachedHardwareConnected,
                ReadEnumValue(parameters[4].ParameterType, gotoState),
                ReadEnumValue(parameters[5].ParameterType, moveAxisState)
            });
        }

        internal object CreateStatusSnapshotWithUnknownInternalStates()
        {
            ConstructorInfo constructor = StatusSnapshotType
                .GetConstructors(InstanceMemberFlags)
                .Single();

            ParameterInfo[] parameters = constructor.GetParameters();

            return constructor.Invoke(new object?[]
            {
                new DateTime(2026, 8, 12, 12, 34, 56, DateTimeKind.Utc),
                0,
                null,
                false,
                Enum.ToObject(parameters[4].ParameterType, int.MaxValue),
                Enum.ToObject(parameters[5].ParameterType, int.MaxValue)
            });
        }

        internal byte[] SerializeStatusWire(object snapshot)
        {
            if (!StatusSnapshotType.IsInstanceOfType(snapshot))
            {
                throw new XunitException(
                    $"Expected an instance of '{StatusSnapshotType.FullName}'.");
            }

            return ReadValue<byte[]>(
                InvokeStatusWireCodecMethod(
                    "SerializeStatus",
                    new[] { StatusSnapshotType },
                    snapshot),
                "return value from StatusWireCodec.SerializeStatus");
        }

        internal object DeserializeStatusWire(byte[] payload)
        {
            return ReadValue<object>(
                InvokeStatusWireCodecMethod(
                    "DeserializeStatus",
                    new[] { typeof(byte[]) },
                    payload),
                "return value from StatusWireCodec.DeserializeStatus");
        }

        internal byte[] FrameStatusPayload(byte[] payload)
        {
            return ReadValue<byte[]>(
                InvokeStatusWireCodecMethod(
                    "FramePayload",
                    new[] { typeof(byte[]) },
                    payload),
                "return value from StatusWireCodec.FramePayload");
        }

        internal object ReadStatusWireFrame(Stream stream)
        {
            return ReadValue<object>(
                InvokeStatusWireCodecMethod(
                    "ReadFrame",
                    new[] { typeof(Stream) },
                    stream),
                "return value from StatusWireCodec.ReadFrame");
        }

        internal async Task<object> ReadStatusWireFrameAsync(
            Stream stream,
            CancellationToken cancellationToken)
        {
            object taskValue = ReadValue<object>(
                InvokeStatusWireCodecMethod(
                    "ReadFrameAsync",
                    new[] { typeof(Stream), typeof(CancellationToken) },
                    stream,
                    cancellationToken),
                "return value from StatusWireCodec.ReadFrameAsync");

            var task = (Task)taskValue;
            await task.ConfigureAwait(false);

            PropertyInfo result = RequireProperty(
                task.GetType(),
                "Result",
                InstanceMemberFlags);

            return ReadValue<object>(
                result.GetValue(task, null),
                "result from StatusWireCodec.ReadFrameAsync");
        }

        internal T ReadStatusWireMessageProperty<T>(
            object message,
            string propertyName)
        {
            if (!StatusWireMessageType.IsInstanceOfType(message))
            {
                throw new XunitException(
                    $"Expected an instance of '{StatusWireMessageType.FullName}'.");
            }

            PropertyInfo property = RequireProperty(
                StatusWireMessageType,
                propertyName,
                InstanceMemberFlags);

            return ReadValue<T>(
                property.GetValue(message, null),
                $"property '{StatusWireMessageType.FullName}.{property.Name}'");
        }

        internal object CreateLatestWinsStatusPublisher(
            Func<object, Task>? deliverAsync,
            Action<Exception>? reportFailure = null)
        {
            Type consumerType = typeof(Func<,>).MakeGenericType(
                StatusSnapshotType,
                typeof(Task));

            Delegate? typedConsumer = null;

            if (deliverAsync != null)
            {
                ParameterExpression snapshot = Expression.Parameter(
                    StatusSnapshotType,
                    "snapshot");

                typedConsumer = Expression.Lambda(
                        consumerType,
                        Expression.Invoke(
                            Expression.Constant(deliverAsync),
                            Expression.Convert(snapshot, typeof(object))),
                        snapshot)
                    .Compile();
            }

            ConstructorInfo? constructor =
                LatestWinsStatusPublisherType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[] { consumerType, typeof(Action<Exception>) },
                    null);

            if (constructor == null)
            {
                throw new XunitException(
                    $"Required constructor on " +
                    $"'{LatestWinsStatusPublisherType.FullName}' was not found.");
            }

            try
            {
                return constructor.Invoke(new object?[]
                {
                    typedConsumer,
                    reportFailure
                });
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        internal bool PublishLatestWinsStatus(
            object publisher,
            object? snapshot)
        {
            MethodInfo method = RequireInstanceMethod(
                LatestWinsStatusPublisherType,
                "Publish",
                new[] { StatusSnapshotType });

            try
            {
                return ReadValue<bool>(
                    method.Invoke(publisher, new[] { snapshot }),
                    $"return value from " +
                    $"{LatestWinsStatusPublisherType.FullName}.{method.Name}");
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        internal void DisposeLatestWinsStatusPublisher(object publisher)
        {
            ((IDisposable)publisher).Dispose();
        }

        internal bool ReadLatestWinsStatusPublisherDrainActive(
            object publisher)
        {
            FieldInfo? syncRoot = LatestWinsStatusPublisherType.GetField(
                "syncRoot",
                InstanceMemberFlags);

            FieldInfo? drainActive = LatestWinsStatusPublisherType.GetField(
                "drainActive",
                InstanceMemberFlags);

            if (syncRoot == null || drainActive == null)
            {
                throw new XunitException(
                    $"Required synchronization fields on " +
                    $"'{LatestWinsStatusPublisherType.FullName}' were not found.");
            }

            object gate = ReadValue<object>(
                syncRoot.GetValue(publisher),
                $"field '{LatestWinsStatusPublisherType.FullName}.syncRoot'");

            lock (gate)
            {
                return ReadValue<bool>(
                    drainActive.GetValue(publisher),
                    $"field " +
                    $"'{LatestWinsStatusPublisherType.FullName}.drainActive'");
            }
        }

        internal object CreateNamedPipeStatusTransport(
            string pipeName,
            Action? clientConnected = null,
            Action<Exception>? reportFailure = null)
        {
            ConstructorInfo constructor =
                NamedPipeStatusTransportType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(Action),
                        typeof(Action<Exception>)
                    },
                    null);

            if (constructor == null)
            {
                throw new XunitException(
                    $"Required constructor on " +
                    $"'{NamedPipeStatusTransportType.FullName}' was not found.");
            }

            try
            {
                object transport = constructor.Invoke(
                    new object?[]
                    {
                        pipeName,
                        clientConnected,
                        reportFailure
                    });

                if (!NamedPipeStatusTransportType.IsInstanceOfType(transport))
                {
                    throw new XunitException(
                        $"Constructor did not return " +
                        $"'{NamedPipeStatusTransportType.FullName}'.");
                }

                return transport;
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        internal void StartNamedPipeStatusTransport(
            object transport)
        {
            InvokeNamedPipeStatusTransportMethod(
                transport,
                "Start",
                Type.EmptyTypes);
        }

        internal async Task SendNamedPipeStatusAsync(
            object transport,
            object snapshot)
        {
            if (!StatusSnapshotType.IsInstanceOfType(snapshot))
            {
                throw new XunitException(
                    $"Expected an instance of '{StatusSnapshotType.FullName}'.");
            }

            object taskValue = ReadValue<object>(
                InvokeNamedPipeStatusTransportMethod(
                    transport,
                    "SendStatusAsync",
                    new[] { StatusSnapshotType },
                    snapshot),
                "return value from " +
                "NamedPipeStatusTransport.SendStatusAsync");

            await ((Task)taskValue)
                .ConfigureAwait(false);
        }

        internal void DisposeNamedPipeStatusTransport(
            object transport)
        {
            if (!NamedPipeStatusTransportType.IsInstanceOfType(transport))
            {
                throw new XunitException(
                    $"Expected an instance of " +
                    $"'{NamedPipeStatusTransportType.FullName}'.");
            }

            ((IDisposable)transport).Dispose();
        }
        internal void InjectProtocol(Lx200Protocol protocol)
        {
            WriteHardwareField(
                TelescopeHardwareMembers.Protocol,
                protocol);
        }

        internal string ReadSlewTrackingStateName()
        {
            object state = ReadHardwareField<object>(
                TelescopeHardwareMembers.SlewTrackingState);

            return state.ToString();
        }

        internal void WriteSlewTrackingState(string valueName)
        {
            WriteHardwareField(
                TelescopeHardwareMembers.SlewTrackingState,
                ReadPrivateEnumValue(
                    SlewTrackingStateTypeName,
                    valueName));
        }

        internal void InvokeAbortSlew()
        {
            InvokeHardwareMethod(
                "AbortSlew",
                Type.EmptyTypes);
        }

        internal void InvokeSlewToCoordinatesAsync(
            double rightAscension,
            double declination)
        {
            InvokeHardwareMethod(
                "SlewToCoordinatesAsync",
                new[] { typeof(double), typeof(double) },
                rightAscension,
                declination);
        }

        internal void InvokeFinalDisconnect(
            Guid uniqueId)
        {
            InvokeHardwareMethod(
                "SetConnected",
                new[] { typeof(Guid), typeof(bool) },
                uniqueId,
                false);
        }

        internal void InvokeMoveAxis(
            Guid uniqueId,
            string axisValueName,
            double rate)
        {
            Type telescopeAxesType = RequireReferencedType(
                TelescopeAxesAssemblyName,
                TelescopeAxesTypeName);

            object axisValue = ReadEnumValue(
                telescopeAxesType,
                axisValueName);

            InvokeHardwareMethod(
                "MoveAxis",
                new[]
                {
                    typeof(Guid),
                    telescopeAxesType,
                    typeof(double)
                },
                uniqueId,
                axisValue,
                rate);
        }

        internal bool InvokeUpdateSlewTrackingStateFromCoordinates(
            double currentRightAscension,
            double currentDeclination,
            DateTime nowUtc)
        {
            return ReadValue<bool>(
                InvokeHardwareMethod(
                    "UpdateSlewTrackingStateFromCoordinates",
                    new[]
                    {
                        typeof(double),
                        typeof(double),
                        typeof(DateTime)
                    },
                    currentRightAscension,
                    currentDeclination,
                    nowUtc),
                "return value from " +
                "TelescopeHardware.UpdateSlewTrackingStateFromCoordinates");
        }

        internal bool InvokeUpdateMoveAxisStateFromCoordinates(
            double currentRightAscension,
            double currentDeclination,
            DateTime nowUtc)
        {
            return ReadValue<bool>(
                InvokeHardwareMethod(
                    "UpdateMoveAxisStateFromCoordinates",
                    new[]
                    {
                        typeof(double),
                        typeof(double),
                        typeof(DateTime)
                    },
                    currentRightAscension,
                    currentDeclination,
                    nowUtc),
                "return value from " +
                "TelescopeHardware.UpdateMoveAxisStateFromCoordinates");
        }

        internal object ReadPrivateEnumValue(
            string enumTypeName,
            string valueName)
        {
            Type enumType = RequireNestedType(
                TelescopeHardwareType,
                enumTypeName);

            return ReadEnumValue(
                enumType,
                valueName);
        }

        private static object ReadEnumValue(
            Type enumType,
            string valueName)
        {
            if (!enumType.IsEnum)
            {
                throw new XunitException(
                    $"Required type '{enumType.FullName}' is not an enum.");
            }

            try
            {
                return Enum.Parse(enumType, valueName, false);
            }
            catch (Exception ex)
            {
                throw new XunitException(
                    $"Required enum value '{enumType.FullName}.{valueName}' " +
                    $"was not found. {ex.Message}");
            }
        }

        internal object? InvokeHardwareMethod(
            string methodName,
            Type[] parameterTypes,
            params object?[] arguments)
        {
            MethodInfo method = RequireMethod(
                TelescopeHardwareType,
                methodName,
                parameterTypes);

            try
            {
                return method.Invoke(null, arguments);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        private object? InvokeServerMethod(
            string methodName,
            Type[] parameterTypes,
            params object?[] arguments)
        {
            MethodInfo method = RequireMethod(
                ServerType,
                methodName,
                parameterTypes);

            try
            {
                return method.Invoke(null, arguments);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        private object InvokeNamedPipeStatusTransportMethod(
            object transport,
            string methodName,
            Type[] parameterTypes,
            params object[] arguments)
        {
            if (!NamedPipeStatusTransportType.IsInstanceOfType(transport))
            {
                throw new XunitException(
                    $"Expected an instance of " +
                    $"'{NamedPipeStatusTransportType.FullName}'.");
            }

            MethodInfo method = RequireInstanceMethod(
                NamedPipeStatusTransportType,
                methodName,
                parameterTypes);

            try
            {
                return method.Invoke(
                    transport,
                    arguments);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }
        private object? InvokeStatusWireCodecMethod(
            string methodName,
            Type[] parameterTypes,
            params object?[] arguments)
        {
            MethodInfo method = RequireMethod(
                StatusWireCodecType,
                methodName,
                parameterTypes);

            try
            {
                return method.Invoke(null, arguments);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        private static object? ReadStaticField(
            Type declaringType,
            string fieldName)
        {
            return RequireField(
                    declaringType,
                    fieldName)
                .GetValue(null);
        }

        private static void WriteStaticField(
            Type declaringType,
            string fieldName,
            object? value)
        {
            RequireField(
                    declaringType,
                    fieldName)
                .SetValue(null, value);
        }

        private static Type RequireType(
            Assembly assembly,
            string typeName)
        {
            Type? type = assembly.GetType(
                typeName,
                false,
                false);

            if (type == null)
            {
                throw new XunitException(
                    $"Required type '{typeName}' was not found in " +
                    $"assembly '{assembly.FullName}'.");
            }

            return type;
        }

        private Type RequireReferencedType(
            string assemblyName,
            string typeName)
        {
            AssemblyName? reference = DriverAssembly
                .GetReferencedAssemblies()
                .SingleOrDefault(candidate =>
                    string.Equals(
                        candidate.Name,
                        assemblyName,
                        StringComparison.OrdinalIgnoreCase));

            if (reference == null)
            {
                throw new XunitException(
                    $"Required assembly reference '{assemblyName}' was not " +
                    $"found in '{DriverAssembly.FullName}'.");
            }

            return RequireType(
                Assembly.Load(reference),
                typeName);
        }

        private static Type RequireNestedType(
            Type declaringType,
            string typeName)
        {
            Type? type = declaringType.GetNestedType(
                typeName,
                BindingFlags.Public | BindingFlags.NonPublic);

            if (type == null)
            {
                throw new XunitException(
                    $"Required nested type '{declaringType.FullName}+{typeName}' " +
                    "was not found.");
            }

            return type;
        }

        private static FieldInfo RequireField(
            Type declaringType,
            string fieldName)
        {
            FieldInfo? field = declaringType.GetField(
                fieldName,
                StaticMemberFlags);

            if (field == null)
            {
                throw new XunitException(
                    $"Required static field '{declaringType.FullName}.{fieldName}' " +
                    "was not found.");
            }

            return field;
        }

        private static PropertyInfo RequireProperty(
            Type declaringType,
            string propertyName,
            BindingFlags bindingFlags)
        {
            PropertyInfo? property = declaringType.GetProperty(
                propertyName,
                bindingFlags);

            if (property == null)
            {
                throw new XunitException(
                    $"Required property '{declaringType.FullName}.{propertyName}' " +
                    "was not found.");
            }

            return property;
        }

        private static MethodInfo RequireMethod(
            Type declaringType,
            string methodName,
            Type[] parameterTypes)
        {
            MethodInfo? method = declaringType.GetMethod(
                methodName,
                StaticMemberFlags,
                null,
                parameterTypes,
                null);

            if (method == null)
            {
                string parameters = string.Join(
                    ", ",
                    parameterTypes.Select(type => type.FullName));

                throw new XunitException(
                    $"Required static method '{declaringType.FullName}." +
                    $"{methodName}({parameters})' was not found.");
            }

            return method;
        }

        private static MethodInfo RequireInstanceMethod(
            Type declaringType,
            string methodName,
            Type[] parameterTypes)
        {
            MethodInfo? method = declaringType.GetMethod(
                methodName,
                InstanceMemberFlags,
                null,
                parameterTypes,
                null);

            if (method == null)
            {
                string parameters = string.Join(
                    ", ",
                    parameterTypes.Select(type => type.FullName));

                throw new XunitException(
                    $"Required instance method '{declaringType.FullName}." +
                    $"{methodName}({parameters})' was not found.");
            }

            return method;
        }

        private static T ReadValue<T>(
            object? value,
            string memberDescription)
        {
            if (value == null)
            {
                if (default(T) == null)
                {
                    return default!;
                }

                throw new XunitException(
                    $"Required {memberDescription} returned null instead of " +
                    $"'{typeof(T).FullName}'.");
            }

            if (!(value is T typedValue))
            {
                throw new XunitException(
                    $"Required {memberDescription} returned " +
                    $"'{value.GetType().FullName}' instead of " +
                    $"'{typeof(T).FullName}'.");
            }

            return typedValue;
        }
    }
}
