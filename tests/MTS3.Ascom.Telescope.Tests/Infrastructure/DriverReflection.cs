using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using MTS3.Core.Protocol;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests.Infrastructure
{
    internal static class TelescopeHardwareMembers
    {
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

    internal sealed class DriverReflection
    {
        internal const string DriverProgId = "ASCOM.MtsMTS3Telescope.Telescope";

        private const string TelescopeTypeName =
            "ASCOM.MtsMTS3Telescope.Telescope.Telescope";

        private const string TelescopeHardwareTypeName =
            "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware";

        private const string ServerTypeName = "ASCOM.LocalServer.Server";
        private const string TelescopeDriverProgIdFieldName = "DriverProgId";
        private const string TelescopeDriverDescriptionFieldName = "DriverDescription";
        private const string ServerObjectCountPropertyName = "ObjectCount";
        private const string TraceLoggerEnabledPropertyName = "Enabled";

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
            Type serverType)
        {
            DriverAssembly = driverAssembly;
            TelescopeType = telescopeType;
            TelescopeHardwareType = telescopeHardwareType;
            ServerType = serverType;
        }

        internal Assembly DriverAssembly { get; }

        private Type TelescopeType { get; }

        private Type TelescopeHardwareType { get; }

        private Type ServerType { get; }

        internal static DriverReflection Load()
        {
            Assembly driverAssembly =
                typeof(global::ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                    .Assembly;

            return new DriverReflection(
                driverAssembly,
                RequireType(driverAssembly, TelescopeTypeName),
                RequireType(driverAssembly, TelescopeHardwareTypeName),
                RequireType(driverAssembly, ServerTypeName));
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

        internal void InjectProtocol(Lx200Protocol protocol)
        {
            WriteHardwareField(
                TelescopeHardwareMembers.Protocol,
                protocol);
        }

        internal object ReadPrivateEnumValue(
            string enumTypeName,
            string valueName)
        {
            Type enumType = RequireNestedType(
                TelescopeHardwareType,
                enumTypeName);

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
