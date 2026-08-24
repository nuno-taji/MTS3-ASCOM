using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using MTS3.Core.FramingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingControlBridgeStopProgressArmingTests
    {
        private const BindingFlags InstanceFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void NormalStop_Success_RequestsProgressOnce()
        {
            int stopCallCount = 0;
            int progressRequestCount = 0;

            using (IDisposable bridge =
                CreateBridge(
                    message => true,
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                string sessionId =
                    Guid.NewGuid().ToString("D");

                FramingStartResultWireMessage start =
                    InvokeStart(
                        bridge,
                        sessionId);

                Assert.True(
                    start.Accepted);

                FramingStopResultWireMessage stop =
                    InvokeStop(
                        bridge,
                        sessionId);

                Assert.True(
                    stop.Accepted);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    1,
                    progressRequestCount);
            }
        }

        [Fact]
        public void ActiveClientDisconnect_Success_RequestsProgressOnce()
        {
            int stopCallCount = 0;
            int progressRequestCount = 0;

            using (IDisposable bridge =
                CreateBridge(
                    message => true,
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                string sessionId =
                    Guid.NewGuid().ToString("D");

                FramingStartResultWireMessage start =
                    InvokeStart(
                        bridge,
                        sessionId);

                Assert.True(
                    start.Accepted);

                InvokeClientDisconnected(
                    bridge);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    1,
                    progressRequestCount);
            }
        }

        [Fact]
        public void UncertainStartFailure_SafetyStopSuccess_RequestsProgressOnce()
        {
            var startFailure =
                new InvalidOperationException(
                    "scripted FC-4C2I2 uncertain START failure");

            int stopCallCount = 0;
            int progressRequestCount = 0;

            using (IDisposable bridge =
                CreateBridge(
                    message => throw startFailure,
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                string sessionId =
                    Guid.NewGuid().ToString("D");

                Exception escaped =
                    Record.Exception(
                        () => InvokeStart(
                            bridge,
                            sessionId));

                Assert.Same(
                    startFailure,
                    escaped);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    1,
                    progressRequestCount);
            }
        }

        [Fact]
        public void StopFailure_DoesNotRequestProgress()
        {
            var stopFailure =
                new InvalidOperationException(
                    "scripted FC-4C2I2 STOP failure");

            int stopCallCount = 0;
            int progressRequestCount = 0;

            using (IDisposable bridge =
                CreateBridge(
                    message => true,
                    () =>
                    {
                        stopCallCount++;
                        throw stopFailure;
                    },
                    () => progressRequestCount++))
            {
                string sessionId =
                    Guid.NewGuid().ToString("D");

                Assert.True(
                    InvokeStart(
                        bridge,
                        sessionId)
                        .Accepted);

                Exception escaped =
                    Record.Exception(
                        () => InvokeStop(
                            bridge,
                            sessionId));

                Assert.Same(
                    stopFailure,
                    escaped);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    0,
                    progressRequestCount);
            }
        }

        [Fact]
        public void DuplicateStop_AlreadyStopping_DoesNotStopOrRequestAgain()
        {
            int stopCallCount = 0;
            int progressRequestCount = 0;

            using (IDisposable bridge =
                CreateBridge(
                    message => true,
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                string sessionId =
                    Guid.NewGuid().ToString("D");

                Assert.True(
                    InvokeStart(
                        bridge,
                        sessionId)
                        .Accepted);

                FramingStopResultWireMessage first =
                    InvokeStop(
                        bridge,
                        sessionId);

                FramingStopResultWireMessage second =
                    InvokeStop(
                        bridge,
                        sessionId);

                Assert.True(
                    first.Accepted);

                Assert.True(
                    second.Accepted);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    1,
                    progressRequestCount);
            }
        }

        [Fact]
        public void Dispose_ActiveSafetyStop_DoesNotRequestProgress()
        {
            int stopCallCount = 0;
            int progressRequestCount = 0;

            IDisposable bridge =
                CreateBridge(
                    message => true,
                    () => stopCallCount++,
                    () => progressRequestCount++);

            try
            {
                string sessionId =
                    Guid.NewGuid().ToString("D");

                Assert.True(
                    InvokeStart(
                        bridge,
                        sessionId)
                        .Accepted);

                bridge.Dispose();

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    0,
                    progressRequestCount);
            }
            finally
            {
                bridge.Dispose();
            }
        }

        private static IDisposable CreateBridge(
            Func<FramingStartWireMessage, bool> startFraming,
            Action stopFraming,
            Action requestStopProgress)
        {
            Type bridgeType =
                typeof(ASCOM.LocalServer.Server)
                    .Assembly
                    .GetType(
                        "ASCOM.LocalServer.FramingControl.FramingControlBridge",
                        true);

            ConstructorInfo constructor =
                bridgeType.GetConstructor(
                    InstanceFlags,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(Func<FramingStartWireMessage, bool>),
                        typeof(Action),
                        typeof(Action),
                        typeof(Action<Exception>)
                    },
                    null);

            Assert.True(
                constructor != null,
                "Required five-argument FramingControlBridge constructor " +
                "(string, Func<FramingStartWireMessage,bool>, Action, " +
                "Action requestStopProgress, Action<Exception>) was not found.");

            object instance =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4C2I2-" +
                            Guid.NewGuid().ToString("N"),
                        startFraming,
                        stopFraming,
                        requestStopProgress,
                        null
                    });

            return
                Assert.IsAssignableFrom<IDisposable>(
                    instance);
        }

        private static FramingStartResultWireMessage InvokeStart(
            IDisposable bridge,
            string sessionId)
        {
            return
                InvokePrivate<
                    FramingStartResultWireMessage>(
                        bridge,
                        "HandleStart",
                        typeof(FramingStartWireMessage),
                        new FramingStartWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartKind,
                            sessionId,
                            FramingWireProtocol.AxisPrimary,
                            FramingWireProtocol.DirectionPositive,
                            FramingWireProtocol.SpeedFast));
        }

        private static FramingStopResultWireMessage InvokeStop(
            IDisposable bridge,
            string sessionId)
        {
            return
                InvokePrivate<
                    FramingStopResultWireMessage>(
                        bridge,
                        "HandleStop",
                        typeof(FramingStopWireMessage),
                        new FramingStopWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StopKind,
                            sessionId));
        }

        private static void InvokeClientDisconnected(
            IDisposable bridge)
        {
            MethodInfo method =
                bridge
                    .GetType()
                    .GetMethod(
                        "HandleClientDisconnected",
                        InstanceFlags,
                        null,
                        Type.EmptyTypes,
                        null);

            Assert.True(
                method != null,
                "Required private Bridge method " +
                "'HandleClientDisconnected()' was not found.");

            try
            {
                method.Invoke(
                    bridge,
                    null);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(
                        ex.InnerException)
                    .Throw();
            }
        }

        private static T InvokePrivate<T>(
            IDisposable target,
            string methodName,
            Type parameterType,
            object argument)
        {
            MethodInfo method =
                target
                    .GetType()
                    .GetMethod(
                        methodName,
                        InstanceFlags,
                        null,
                        new[]
                        {
                            parameterType
                        },
                        null);

            Assert.True(
                method != null,
                "Required private Bridge method '" +
                methodName +
                "' was not found.");

            try
            {
                object result =
                    method.Invoke(
                        target,
                        new[]
                        {
                            argument
                        });

                return
                    Assert.IsType<T>(
                        result);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(
                        ex.InnerException)
                    .Throw();

                throw;
            }
        }
    }
}