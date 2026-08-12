using System;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace MTS3.Ascom.Telescope.Tests
{
    [Serializable]
    public sealed class ColdSupportCaptureResult
    {
        public bool TelescopeDriverProgIdWasNullBeforeCapture { get; set; }

        public bool TelescopeDriverProgIdRemainedNullAfterCapture { get; set; }

        public int ObjectCountBeforeCapture { get; set; }

        public int ObjectCountAfterCapture { get; set; }

        public string SnapshotTypeName { get; set; } = string.Empty;

        public int ConnectedAscomClientCount { get; set; }

        public bool CachedHardwareConnected { get; set; }

        public bool ProtocolWasNullAfterCapture { get; set; }

        public bool TransportWasNullAfterCapture { get; set; }
    }

    public sealed class ColdSupportCaptureProbe : MarshalByRefObject
    {
        public ColdSupportCaptureResult CaptureStatusBeforeTelescopeConstruction()
        {
            Assembly driverAssembly =
                typeof(global::ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                    .Assembly;

            Type telescopeType = RequireType(
                driverAssembly,
                "ASCOM.MtsMTS3Telescope.Telescope.Telescope");

            Type telescopeHardwareType = RequireType(
                driverAssembly,
                "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware");

            Type providerType = RequireType(
                driverAssembly,
                "ASCOM.LocalServer.Support.SupportStateProvider");

            Type snapshotType = RequireType(
                driverAssembly,
                "ASCOM.LocalServer.Support.StatusSnapshot");

            Type serverType = RequireType(
                driverAssembly,
                "ASCOM.LocalServer.Server");

            FieldInfo telescopeDriverProgId = RequireStaticField(
                telescopeType,
                "DriverProgId");

            PropertyInfo objectCount = RequireProperty(
                serverType,
                "ObjectCount",
                BindingFlags.Static |
                BindingFlags.Public |
                BindingFlags.NonPublic);

            int objectCountBeforeCapture =
                (int)objectCount.GetValue(null, null);

            bool telescopeDriverProgIdWasNullBeforeCapture =
                telescopeDriverProgId.GetValue(null) == null;

            object provider =
                Activator.CreateInstance(providerType, true) ??
                throw new InvalidOperationException(
                    $"Could not create '{providerType.FullName}'.");

            MethodInfo captureStatus = RequireMethod(
                providerType,
                "CaptureStatus");

            object snapshot;

            try
            {
                snapshot =
                    captureStatus.Invoke(provider, null) ??
                    throw new InvalidOperationException(
                        "SupportStateProvider returned null.");
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }

            if (!snapshotType.IsInstanceOfType(snapshot))
            {
                throw new InvalidOperationException(
                    "SupportStateProvider did not return StatusSnapshot.");
            }

            PropertyInfo clientCount = RequireProperty(
                snapshotType,
                "ConnectedAscomClientCount",
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic);

            PropertyInfo cachedHardwareConnected = RequireProperty(
                snapshotType,
                "CachedHardwareConnected",
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic);

            FieldInfo protocol = RequireStaticField(
                telescopeHardwareType,
                "protocol");

            FieldInfo transport = RequireStaticField(
                telescopeHardwareType,
                "transport");

            return new ColdSupportCaptureResult
            {
                TelescopeDriverProgIdWasNullBeforeCapture =
                    telescopeDriverProgIdWasNullBeforeCapture,
                TelescopeDriverProgIdRemainedNullAfterCapture =
                    telescopeDriverProgId.GetValue(null) == null,
                ObjectCountBeforeCapture =
                    objectCountBeforeCapture,
                ObjectCountAfterCapture =
                    (int)objectCount.GetValue(null, null),
                SnapshotTypeName =
                    snapshot.GetType().FullName ?? string.Empty,
                ConnectedAscomClientCount =
                    (int)clientCount.GetValue(snapshot, null),
                CachedHardwareConnected =
                    (bool)cachedHardwareConnected.GetValue(snapshot, null),
                ProtocolWasNullAfterCapture =
                    protocol.GetValue(null) == null,
                TransportWasNullAfterCapture =
                    transport.GetValue(null) == null
            };
        }

        public override object InitializeLifetimeService()
        {
            return null!;
        }

        private static Type RequireType(
            Assembly assembly,
            string typeName)
        {
            return assembly.GetType(
                typeName,
                false,
                false) ??
                throw new InvalidOperationException(
                    $"Required type '{typeName}' was not found.");
        }

        private static FieldInfo RequireStaticField(
            Type declaringType,
            string fieldName)
        {
            return declaringType.GetField(
                fieldName,
                BindingFlags.Static |
                BindingFlags.Public |
                BindingFlags.NonPublic) ??
                throw new InvalidOperationException(
                    $"Required field '{declaringType.FullName}.{fieldName}' was not found.");
        }

        private static PropertyInfo RequireProperty(
            Type declaringType,
            string propertyName,
            BindingFlags bindingFlags)
        {
            return declaringType.GetProperty(
                propertyName,
                bindingFlags) ??
                throw new InvalidOperationException(
                    $"Required property '{declaringType.FullName}.{propertyName}' was not found.");
        }

        private static MethodInfo RequireMethod(
            Type declaringType,
            string methodName)
        {
            return declaringType.GetMethod(
                methodName,
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic) ??
                throw new InvalidOperationException(
                    $"Required method '{declaringType.FullName}.{methodName}' was not found.");
        }
    }
}
