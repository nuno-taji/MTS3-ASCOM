using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using MTS3.Core.FramingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingLocalServerStopOnlyTimerTests
    {
        private const BindingFlags StaticFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private const BindingFlags InstanceFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void StopProgressRequest_PostsWithoutStartingSynchronously()
        {
            var context =
                new QueuedSynchronizationContext();

            int startCallCount = 0;

            Action request =
                CreateStopProgressRequest(
                    context,
                    () => startCallCount++);

            request();

            Assert.Equal(
                0,
                startCallCount);

            Assert.Equal(
                1,
                context.PendingCount);
        }

        [Fact]
        public void StopProgressRequest_PostedCallback_StartsOnce()
        {
            var context =
                new QueuedSynchronizationContext();

            int startCallCount = 0;

            Action request =
                CreateStopProgressRequest(
                    context,
                    () => startCallCount++);

            request();

            Assert.Equal(
                0,
                startCallCount);

            Assert.Equal(
                1,
                context.PendingCount);

            context.RunNext();

            Assert.Equal(
                1,
                startCallCount);

            Assert.Equal(
                0,
                context.PendingCount);
        }

        [Fact]
        public void ProgressTimer_PhysicalStopConfirmed_StopsTimer()
        {
            using (IDisposable bridge =
                CreateSuccessfullyStoppingBridge())
            {
                object timer =
                    CreateProgressTimer(
                        bridge,
                        () => true);

                try
                {
                    InvokeTimerMethod(
                        timer,
                        "Start");

                    Assert.True(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));

                    RaiseTick(
                        timer);

                    Assert.False(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));
                }
                finally
                {
                    DisposeTimer(
                        timer);
                }
            }
        }

        [Fact]
        public void ProgressTimer_NotYetConfirmed_RemainsEnabled()
        {
            using (IDisposable bridge =
                CreateSuccessfullyStoppingBridge())
            {
                object timer =
                    CreateProgressTimer(
                        bridge,
                        () => false);

                try
                {
                    InvokeTimerMethod(
                        timer,
                        "Start");

                    RaiseTick(
                        timer);

                    Assert.True(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));
                }
                finally
                {
                    DisposeTimer(
                        timer);
                }
            }
        }

        [Fact]
        public void ProgressTimer_ProgressFailure_RemainsEnabled()
        {
            var scriptedFailure =
                new InvalidOperationException(
                    "scripted FC-4C2I1 progress failure");

            using (IDisposable bridge =
                CreateSuccessfullyStoppingBridge())
            {
                object timer =
                    CreateProgressTimer(
                        bridge,
                        () => throw scriptedFailure);

                try
                {
                    InvokeTimerMethod(
                        timer,
                        "Start");

                    Exception escaped =
                        Record.Exception(
                            () => RaiseTick(
                                timer));

                    Assert.Null(
                        escaped);

                    Assert.True(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));
                }
                finally
                {
                    DisposeTimer(
                        timer);
                }
            }
        }

        private static Action CreateStopProgressRequest(
            SynchronizationContext synchronizationContext,
            Action startProgressTimer)
        {
            MethodInfo method =
                typeof(ASCOM.LocalServer.Server)
                    .GetMethod(
                        "CreateFramingStopProgressRequest",
                        StaticFlags,
                        null,
                        new[]
                        {
                            typeof(SynchronizationContext),
                            typeof(Action)
                        },
                        null);

            Assert.True(
                method != null,
                "Required Server.CreateFramingStopProgressRequest(" +
                "SynchronizationContext, Action) was not found.");

            try
            {
                object result =
                    method.Invoke(
                        null,
                        new object[]
                        {
                            synchronizationContext,
                            startProgressTimer
                        });

                return
                    Assert.IsType<Action>(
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

        private static object CreateProgressTimer(
            IDisposable bridge,
            Func<bool> progressFramingStop)
        {
            MethodInfo method =
                typeof(ASCOM.LocalServer.Server)
                    .GetMethod(
                        "CreateFramingStopProgressTimer",
                        StaticFlags,
                        null,
                        new[]
                        {
                            bridge.GetType(),
                            typeof(Func<bool>)
                        },
                        null);

            Assert.True(
                method != null,
                "Required Server.CreateFramingStopProgressTimer " +
                "method was not found.");

            try
            {
                object result =
                    method.Invoke(
                        null,
                        new object[]
                        {
                            bridge,
                            progressFramingStop
                        });

                Assert.NotNull(
                    result);

                Assert.Equal(
                    "System.Windows.Forms.Timer",
                    result.GetType().FullName);

                return result;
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

        private static void InvokeTimerMethod(
            object timer,
            string methodName)
        {
            MethodInfo method =
                timer
                    .GetType()
                    .GetMethod(
                        methodName,
                        BindingFlags.Instance |
                        BindingFlags.Public,
                        null,
                        Type.EmptyTypes,
                        null);

            Assert.True(
                method != null,
                "Required Timer method '" +
                methodName +
                "' was not found.");

            try
            {
                method.Invoke(
                    timer,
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

        private static void RaiseTick(
            object timer)
        {
            MethodInfo method =
                timer
                    .GetType()
                    .GetMethod(
                        "OnTick",
                        InstanceFlags,
                        null,
                        new[]
                        {
                            typeof(EventArgs)
                        },
                        null);

            Assert.True(
                method != null,
                "Timer.OnTick(EventArgs) was not found.");

            try
            {
                method.Invoke(
                    timer,
                    new object[]
                    {
                        EventArgs.Empty
                    });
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

        private static T ReadRequiredProperty<T>(
            object target,
            string propertyName)
        {
            PropertyInfo property =
                target
                    .GetType()
                    .GetProperty(
                        propertyName,
                        BindingFlags.Instance |
                        BindingFlags.Public);

            Assert.True(
                property != null,
                "Required property '" +
                propertyName +
                "' was not found.");

            object value =
                property.GetValue(
                    target);

            return
                Assert.IsType<T>(
                    value);
        }

        private static void DisposeTimer(
            object timer)
        {
            if (timer is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        private static IDisposable
            CreateSuccessfullyStoppingBridge()
        {
            const string sessionId =
                "11111111-2222-3333-4444-555555555555";

            IDisposable bridge =
                CreateBridge(
                    message => true,
                    () => { });

            FramingStartResultWireMessage startResult =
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

            Assert.True(
                startResult.Accepted);

            FramingStopResultWireMessage stopResult =
                InvokePrivate<
                    FramingStopResultWireMessage>(
                        bridge,
                        "HandleStop",
                        typeof(FramingStopWireMessage),
                        new FramingStopWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StopKind,
                            sessionId));

            Assert.True(
                stopResult.Accepted);

            return bridge;
        }

        private static IDisposable CreateBridge(
            Func<FramingStartWireMessage, bool> startFraming,
            Action stopFraming)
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
                        typeof(Action<Exception>)
                    },
                    null);

            Assert.True(
                constructor != null,
                "Required four-argument FramingControlBridge " +
                "constructor was not found.");

            object instance =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4C2I1-" +
                            Guid.NewGuid().ToString("N"),
                        startFraming,
                        stopFraming,
                        null
                    });

            return
                Assert.IsAssignableFrom<IDisposable>(
                    instance);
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

        private sealed class QueuedSynchronizationContext :
            SynchronizationContext
        {
            private readonly Queue<Action> pending =
                new Queue<Action>();

            internal int PendingCount
            {
                get
                {
                    return pending.Count;
                }
            }

            public override void Post(
                SendOrPostCallback callback,
                object state)
            {
                if (callback == null)
                {
                    throw new ArgumentNullException(
                        nameof(callback));
                }

                pending.Enqueue(
                    () => callback(
                        state));
            }

            internal void RunNext()
            {
                Assert.True(
                    pending.Count > 0,
                    "No posted callback is pending.");

                Action action =
                    pending.Dequeue();

                action();
            }
        }
    }
}