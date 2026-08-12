using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests.Infrastructure
{
    internal sealed class TelescopeHardwareStateScope : IDisposable
    {
        private static readonly string[] StateFieldNames =
        {
            TelescopeHardwareMembers.ConnectedState,
            TelescopeHardwareMembers.Protocol,
            TelescopeHardwareMembers.Transport,

            TelescopeHardwareMembers.SlewTrackingState,
            TelescopeHardwareMembers.HasPreviousSlewCoordinates,
            TelescopeHardwareMembers.PreviousSlewRightAscension,
            TelescopeHardwareMembers.PreviousSlewDeclination,
            TelescopeHardwareMembers.SlewTargetRightAscension,
            TelescopeHardwareMembers.SlewTargetDeclination,
            TelescopeHardwareMembers.SlewStartedUtc,
            TelescopeHardwareMembers.LastSlewMotionUtc,
            TelescopeHardwareMembers.SlewStoppingStartedUtc,

            TelescopeHardwareMembers.MoveAxisState,
            TelescopeHardwareMembers.MoveAxisOwnerUniqueId,
            TelescopeHardwareMembers.HasPreviousMoveAxisCoordinates,
            TelescopeHardwareMembers.PreviousMoveAxisRightAscension,
            TelescopeHardwareMembers.PreviousMoveAxisDeclination,
            TelescopeHardwareMembers.MoveAxisStartedUtc,
            TelescopeHardwareMembers.HasMoveAxisMotionStarted,
            TelescopeHardwareMembers.LastMoveAxisMotionUtc,
            TelescopeHardwareMembers.MoveAxisStoppingStartedUtc
        };

        private readonly DriverReflection reflection;
        private readonly Dictionary<string, object?> stateValues;
        private readonly IList uniqueIdsReference;
        private readonly object[] uniqueIdContents;
        private readonly bool traceLoggerEnabled;
        private readonly object? telescopeDriverProgId;
        private readonly object? telescopeDriverDescription;
        private bool disposed;

        private TelescopeHardwareStateScope(
            DriverReflection reflection,
            object? telescopeDriverProgId,
            object? telescopeDriverDescription)
        {
            this.reflection = reflection;
            this.telescopeDriverProgId = telescopeDriverProgId;
            this.telescopeDriverDescription = telescopeDriverDescription;

            stateValues = StateFieldNames.ToDictionary(
                fieldName => fieldName,
                fieldName => reflection.ReadHardwareField<object?>(fieldName));

            uniqueIdsReference = reflection.ReadHardwareField<IList>(
                TelescopeHardwareMembers.UniqueIds);

            uniqueIdContents = uniqueIdsReference
                .Cast<object>()
                .ToArray();

            traceLoggerEnabled = reflection.ReadTraceLoggerEnabled();
        }

        internal bool ConnectedState =>
            reflection.ReadHardwareField<bool>(
                TelescopeHardwareMembers.ConnectedState);

        internal object? Protocol =>
            reflection.ReadHardwareField<object?>(
                TelescopeHardwareMembers.Protocol);

        internal object? SerialTransport =>
            reflection.ReadHardwareField<object?>(
                TelescopeHardwareMembers.Transport);

        internal bool TraceLoggerEnabled =>
            reflection.ReadTraceLoggerEnabled();

        internal static TelescopeHardwareStateScope Create(
            DriverReflection reflection)
        {
            object? originalDriverProgId =
                reflection.ReadTelescopeDriverProgId();

            object? originalDriverDescription =
                reflection.ReadTelescopeDriverDescription();

            reflection.WriteTelescopeDriverProgId(
                DriverReflection.DriverProgId);

            try
            {
                reflection.InitializeTelescopeHardware();

                var scope = new TelescopeHardwareStateScope(
                    reflection,
                    originalDriverProgId,
                    originalDriverDescription);

                try
                {
                    reflection.WriteTraceLoggerEnabled(false);
                    return scope;
                }
                catch
                {
                    scope.Dispose();
                    throw;
                }
            }
            catch
            {
                reflection.WriteTelescopeDriverProgId(
                    originalDriverProgId);

                reflection.WriteTelescopeDriverDescription(
                    originalDriverDescription);

                throw;
            }
        }

        internal void InjectProtocol(Lx200Protocol protocol)
        {
            reflection.InjectProtocol(protocol);
        }

        internal void AssertRestored()
        {
            Assert.True(
                disposed,
                "The TelescopeHardware state scope must be disposed before " +
                "restoration is verified.");

            foreach (KeyValuePair<string, object?> entry in stateValues)
            {
                object? actual =
                    reflection.ReadHardwareField<object?>(entry.Key);

                if (entry.Key == TelescopeHardwareMembers.Protocol ||
                    entry.Key == TelescopeHardwareMembers.Transport)
                {
                    Assert.Same(entry.Value, actual);
                }
                else
                {
                    Assert.Equal(entry.Value, actual);
                }
            }

            IList actualUniqueIds =
                reflection.ReadHardwareField<IList>(
                    TelescopeHardwareMembers.UniqueIds);

            Assert.Same(uniqueIdsReference, actualUniqueIds);
            Assert.Equal(
                uniqueIdContents,
                actualUniqueIds.Cast<object>().ToArray());

            Assert.Equal(
                traceLoggerEnabled,
                reflection.ReadTraceLoggerEnabled());

            Assert.Equal(
                telescopeDriverProgId,
                reflection.ReadTelescopeDriverProgId());

            Assert.Equal(
                telescopeDriverDescription,
                reflection.ReadTelescopeDriverDescription());
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            foreach (KeyValuePair<string, object?> entry in stateValues)
            {
                reflection.WriteHardwareField(
                    entry.Key,
                    entry.Value);
            }

            uniqueIdsReference.Clear();

            foreach (object uniqueId in uniqueIdContents)
            {
                uniqueIdsReference.Add(uniqueId);
            }

            reflection.WriteHardwareField(
                TelescopeHardwareMembers.UniqueIds,
                uniqueIdsReference);

            reflection.WriteTraceLoggerEnabled(traceLoggerEnabled);

            reflection.WriteTelescopeDriverProgId(
                telescopeDriverProgId);

            reflection.WriteTelescopeDriverDescription(
                telescopeDriverDescription);

            disposed = true;
        }
    }
}
