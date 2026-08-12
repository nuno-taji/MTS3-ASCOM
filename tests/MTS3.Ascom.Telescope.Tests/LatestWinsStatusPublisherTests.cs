using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LatestWinsStatusPublisherTests
    {
        private const int DeadlockGuardMilliseconds = 10000;

        [Fact]
        public async Task Publish_SingleSnapshot_DeliversExactInstanceOnce()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshot = reflection.CreateStatusSnapshot(1);
            var delivered = CreateSignal<object>();
            int invocationCount = 0;

            object publisher = reflection.CreateLatestWinsStatusPublisher(
                value =>
                {
                    Interlocked.Increment(ref invocationCount);
                    delivered.TrySetResult(value);
                    return Task.CompletedTask;
                });

            try
            {
                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshot));

                Assert.Same(
                    snapshot,
                    await AwaitWithDeadlockGuard(delivered.Task));

                WaitForDrainToStop(reflection, publisher);
                Assert.Equal(1, Volatile.Read(ref invocationCount));
            }
            finally
            {
                reflection.DisposeLatestWinsStatusPublisher(publisher);
            }
        }

        [Fact]
        public async Task Publish_WhileABlocked_CoalescesBAndCToC()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshotA = reflection.CreateStatusSnapshot(1);
            object snapshotB = reflection.CreateStatusSnapshot(2);
            object snapshotC = reflection.CreateStatusSnapshot(3);
            var aEntered = CreateSignal<bool>();
            var releaseA = CreateSignal<bool>();
            var cDelivered = CreateSignal<bool>();
            var deliveries = new List<object>();

            object publisher = reflection.CreateLatestWinsStatusPublisher(
                async snapshot =>
                {
                    lock (deliveries)
                    {
                        deliveries.Add(snapshot);
                    }

                    if (ReferenceEquals(snapshot, snapshotA))
                    {
                        aEntered.TrySetResult(true);
                        await releaseA.Task.ConfigureAwait(false);
                    }
                    else if (ReferenceEquals(snapshot, snapshotC))
                    {
                        cDelivered.TrySetResult(true);
                    }
                });

            try
            {
                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotA));

                await AwaitWithDeadlockGuard(aEntered.Task);

                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotB));
                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotC));

                releaseA.TrySetResult(true);
                await AwaitWithDeadlockGuard(cDelivered.Task);
                WaitForDrainToStop(reflection, publisher);

                Assert.Equal(
                    new[] { snapshotA, snapshotC },
                    ReadDeliveries(deliveries));
            }
            finally
            {
                releaseA.TrySetResult(true);
                reflection.DisposeLatestWinsStatusPublisher(publisher);
            }
        }

        [Fact]
        public async Task Publish_NeverInvokesConsumerConcurrently()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshotA = reflection.CreateStatusSnapshot(1);
            object finalSnapshot = reflection.CreateStatusSnapshot(20);
            var aEntered = CreateSignal<bool>();
            var releaseA = CreateSignal<bool>();
            var finalDelivered = CreateSignal<bool>();
            int activeInvocationCount = 0;
            int maximumInvocationCount = 0;

            object publisher = reflection.CreateLatestWinsStatusPublisher(
                async snapshot =>
                {
                    int active = Interlocked.Increment(
                        ref activeInvocationCount);

                    UpdateMaximum(ref maximumInvocationCount, active);

                    try
                    {
                        if (ReferenceEquals(snapshot, snapshotA))
                        {
                            aEntered.TrySetResult(true);
                            await releaseA.Task.ConfigureAwait(false);
                        }
                        else if (ReferenceEquals(snapshot, finalSnapshot))
                        {
                            finalDelivered.TrySetResult(true);
                        }
                    }
                    finally
                    {
                        Interlocked.Decrement(ref activeInvocationCount);
                    }
                });

            try
            {
                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotA));

                await AwaitWithDeadlockGuard(aEntered.Task);

                for (int marker = 2; marker < 20; marker++)
                {
                    Assert.True(reflection.PublishLatestWinsStatus(
                        publisher,
                        reflection.CreateStatusSnapshot(marker)));
                }

                Assert.True(reflection.PublishLatestWinsStatus(
                    publisher,
                    finalSnapshot));

                releaseA.TrySetResult(true);
                await AwaitWithDeadlockGuard(finalDelivered.Task);
                WaitForDrainToStop(reflection, publisher);

                Assert.Equal(1, Volatile.Read(ref maximumInvocationCount));
                Assert.Equal(0, Volatile.Read(ref activeInvocationCount));
            }
            finally
            {
                releaseA.TrySetResult(true);
                reflection.DisposeLatestWinsStatusPublisher(publisher);
            }
        }

        [Fact]
        public async Task ConsumerFailure_DoesNotWedgeLaterDelivery()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshotA = reflection.CreateStatusSnapshot(1);
            object snapshotB = reflection.CreateStatusSnapshot(2);
            object snapshotC = reflection.CreateStatusSnapshot(3);
            var expectedFailure = new InvalidOperationException(
                "Expected asynchronous delivery failure.");
            var aEntered = CreateSignal<bool>();
            var failA = CreateSignal<bool>();
            var failureReported = CreateSignal<Exception>();
            var bDelivered = CreateSignal<bool>();
            var cDelivered = CreateSignal<bool>();

            object publisher = reflection.CreateLatestWinsStatusPublisher(
                async snapshot =>
                {
                    if (ReferenceEquals(snapshot, snapshotA))
                    {
                        aEntered.TrySetResult(true);
                        await failA.Task.ConfigureAwait(false);
                        throw expectedFailure;
                    }

                    if (ReferenceEquals(snapshot, snapshotB))
                    {
                        bDelivered.TrySetResult(true);
                    }
                    else if (ReferenceEquals(snapshot, snapshotC))
                    {
                        cDelivered.TrySetResult(true);
                    }
                },
                failure => failureReported.TrySetResult(failure));

            try
            {
                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotA));

                await AwaitWithDeadlockGuard(aEntered.Task);

                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotB));

                failA.TrySetResult(true);

                Assert.Same(
                    expectedFailure,
                    await AwaitWithDeadlockGuard(failureReported.Task));

                await AwaitWithDeadlockGuard(bDelivered.Task);
                WaitForDrainToStop(reflection, publisher);

                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotC));

                await AwaitWithDeadlockGuard(cDelivered.Task);
                WaitForDrainToStop(reflection, publisher);
            }
            finally
            {
                failA.TrySetResult(true);
                reflection.DisposeLatestWinsStatusPublisher(publisher);
            }
        }

        [Fact]
        public async Task SynchronousConsumerAndFailureReporterExceptions_DoNotWedgeDelivery()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshotA = reflection.CreateStatusSnapshot(1);
            object snapshotB = reflection.CreateStatusSnapshot(2);
            var expectedFailure = new InvalidOperationException(
                "Expected synchronous delivery failure.");
            var aEntered = CreateSignal<bool>();
            var failureReported = CreateSignal<Exception>();
            var bDelivered = CreateSignal<bool>();

            using (var releaseA = new ManualResetEventSlim(false))
            {
                object publisher = reflection.CreateLatestWinsStatusPublisher(
                    snapshot =>
                    {
                        if (ReferenceEquals(snapshot, snapshotA))
                        {
                            aEntered.TrySetResult(true);
                            releaseA.Wait();
                            throw expectedFailure;
                        }

                        bDelivered.TrySetResult(true);
                        return Task.CompletedTask;
                    },
                    failure =>
                    {
                        failureReported.TrySetResult(failure);
                        throw new InvalidOperationException(
                            "Expected failure reporter exception.");
                    });

                try
                {
                    Assert.True(reflection.PublishLatestWinsStatus(
                        publisher,
                        snapshotA));

                    await AwaitWithDeadlockGuard(aEntered.Task);

                    Assert.True(reflection.PublishLatestWinsStatus(
                        publisher,
                        snapshotB));

                    releaseA.Set();

                    Assert.Same(
                        expectedFailure,
                        await AwaitWithDeadlockGuard(failureReported.Task));

                    await AwaitWithDeadlockGuard(bDelivered.Task);
                    WaitForDrainToStop(reflection, publisher);
                }
                finally
                {
                    releaseA.Set();
                    reflection.DisposeLatestWinsStatusPublisher(publisher);
                }
            }
        }

        [Fact]
        public async Task Publish_DoesNotWaitForConsumer()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshot = reflection.CreateStatusSnapshot(1);
            var consumerEntered = CreateSignal<bool>();
            var consumerExited = CreateSignal<bool>();
            var publishReturned = CreateSignal<bool>();

            using (var releaseConsumer = new ManualResetEventSlim(false))
            {
                object publisher = reflection.CreateLatestWinsStatusPublisher(
                    value =>
                    {
                        consumerEntered.TrySetResult(true);

                        try
                        {
                            releaseConsumer.Wait();
                            return Task.CompletedTask;
                        }
                        finally
                        {
                            consumerExited.TrySetResult(true);
                        }
                    });

                try
                {
                    Task publishCall = Task.Run(() =>
                    {
                        bool accepted = reflection.PublishLatestWinsStatus(
                            publisher,
                            snapshot);

                        publishReturned.TrySetResult(accepted);
                    });

                    await AwaitWithDeadlockGuard(consumerEntered.Task);

                    Assert.True(
                        await AwaitWithDeadlockGuard(publishReturned.Task));

                    Assert.False(releaseConsumer.IsSet);
                    releaseConsumer.Set();

                    await AwaitWithDeadlockGuard(consumerExited.Task);
                    await AwaitWithDeadlockGuard(publishCall);
                    WaitForDrainToStop(reflection, publisher);
                }
                finally
                {
                    releaseConsumer.Set();
                    reflection.DisposeLatestWinsStatusPublisher(publisher);
                }
            }
        }

        [Fact]
        public async Task ManyUpdatesWhileBlocked_DeliversOnlyNewestPending()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshotA = reflection.CreateStatusSnapshot(1);
            object finalSnapshot = reflection.CreateStatusSnapshot(100);
            var aEntered = CreateSignal<bool>();
            var releaseA = CreateSignal<bool>();
            var finalDelivered = CreateSignal<bool>();
            var deliveries = new List<object>();

            object publisher = reflection.CreateLatestWinsStatusPublisher(
                async snapshot =>
                {
                    lock (deliveries)
                    {
                        deliveries.Add(snapshot);
                    }

                    if (ReferenceEquals(snapshot, snapshotA))
                    {
                        aEntered.TrySetResult(true);
                        await releaseA.Task.ConfigureAwait(false);
                    }
                    else if (ReferenceEquals(snapshot, finalSnapshot))
                    {
                        finalDelivered.TrySetResult(true);
                    }
                });

            try
            {
                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotA));

                await AwaitWithDeadlockGuard(aEntered.Task);

                for (int marker = 2; marker < 100; marker++)
                {
                    Assert.True(reflection.PublishLatestWinsStatus(
                        publisher,
                        reflection.CreateStatusSnapshot(marker)));
                }

                Assert.True(reflection.PublishLatestWinsStatus(
                    publisher,
                    finalSnapshot));

                releaseA.TrySetResult(true);
                await AwaitWithDeadlockGuard(finalDelivered.Task);
                WaitForDrainToStop(reflection, publisher);

                Assert.Equal(
                    new[] { snapshotA, finalSnapshot },
                    ReadDeliveries(deliveries));
            }
            finally
            {
                releaseA.TrySetResult(true);
                reflection.DisposeLatestWinsStatusPublisher(publisher);
            }
        }

        [Fact]
        public async Task Dispose_IsNonBlockingAndRejectsFurtherPublishing()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshotA = reflection.CreateStatusSnapshot(1);
            object snapshotB = reflection.CreateStatusSnapshot(2);
            object snapshotC = reflection.CreateStatusSnapshot(3);
            var aEntered = CreateSignal<bool>();
            var releaseA = CreateSignal<bool>();
            var deliveries = new List<object>();

            object publisher = reflection.CreateLatestWinsStatusPublisher(
                async snapshot =>
                {
                    lock (deliveries)
                    {
                        deliveries.Add(snapshot);
                    }

                    if (ReferenceEquals(snapshot, snapshotA))
                    {
                        aEntered.TrySetResult(true);
                        await releaseA.Task.ConfigureAwait(false);
                    }
                });

            try
            {
                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotA));

                await AwaitWithDeadlockGuard(aEntered.Task);

                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshotB));

                Task disposeCall = Task.Run(() =>
                    reflection.DisposeLatestWinsStatusPublisher(publisher));

                await AwaitWithDeadlockGuard(disposeCall);

                Assert.False(
                    reflection.PublishLatestWinsStatus(publisher, snapshotC));

                reflection.DisposeLatestWinsStatusPublisher(publisher);

                releaseA.TrySetResult(true);
                WaitForDrainToStop(reflection, publisher);

                Assert.Equal(
                    new[] { snapshotA },
                    ReadDeliveries(deliveries));
            }
            finally
            {
                releaseA.TrySetResult(true);
                reflection.DisposeLatestWinsStatusPublisher(publisher);
            }
        }

        [Fact]
        public async Task Dispose_AfterCurrentAccepted_AllowsCurrentToFinish()
        {
            DriverReflection reflection = DriverReflection.Load();
            object snapshotA = reflection.CreateStatusSnapshot(1);
            object snapshotB = reflection.CreateStatusSnapshot(2);
            var delivered = CreateSignal<object>();
            int invocationCount = 0;

            object publisher = reflection.CreateLatestWinsStatusPublisher(
                snapshot =>
                {
                    Interlocked.Increment(ref invocationCount);
                    delivered.TrySetResult(snapshot);
                    return Task.CompletedTask;
                });

            Assert.True(
                reflection.PublishLatestWinsStatus(publisher, snapshotA));

            reflection.DisposeLatestWinsStatusPublisher(publisher);

            Assert.Same(
                snapshotA,
                await AwaitWithDeadlockGuard(delivered.Task));

            WaitForDrainToStop(reflection, publisher);

            Assert.Equal(1, Volatile.Read(ref invocationCount));
            Assert.False(
                reflection.PublishLatestWinsStatus(publisher, snapshotB));
        }

        [Fact]
        public async Task Publisher_HasNoHardwareOrProviderDependency()
        {
            DriverReflection reflection = DriverReflection.Load();
            Type publisherType = reflection.LatestWinsStatusPublisherType;
            FieldInfo[] fields = publisherType.GetFields(
                BindingFlags.Instance |
                BindingFlags.NonPublic);

            Assert.False(publisherType.IsPublic);
            Assert.True(publisherType.IsSealed);
            Assert.Equal(typeof(object), publisherType.BaseType);
            Assert.Equal(new[] { typeof(IDisposable) }, publisherType.GetInterfaces());

            Assert.Equal(6, fields.Length);
            Assert.Single(
                fields,
                field => field.FieldType == typeof(object));
            Assert.Single(
                fields,
                field => field.FieldType == reflection.StatusSnapshotType);
            Assert.Equal(2, fields.Count(field =>
                field.FieldType == typeof(bool)));
            Assert.Single(
                fields,
                field =>
                    field.FieldType.IsGenericType &&
                    field.FieldType.GetGenericTypeDefinition() ==
                        typeof(Func<,>));
            Assert.Single(
                fields,
                field => field.FieldType == typeof(Action<Exception>));

            Assert.DoesNotContain(fields, field =>
                typeof(IEnumerable).IsAssignableFrom(field.FieldType));

            Assert.DoesNotContain(
                fields.SelectMany(field => RelatedTypes(field.FieldType)),
                type => IsForbiddenPublisherDependency(type));

            ConstructorInfo constructor = Assert.Single(
                publisherType.GetConstructors(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic));

            Assert.DoesNotContain(
                constructor
                    .GetParameters()
                    .SelectMany(parameter => RelatedTypes(parameter.ParameterType)),
                type => IsForbiddenPublisherDependency(type));

            ComVisibleAttribute? assemblyVisibility =
                publisherType.Assembly.GetCustomAttribute<ComVisibleAttribute>();

            Assert.NotNull(assemblyVisibility);
            Assert.False(assemblyVisibility!.Value);
            Assert.Null(publisherType.GetCustomAttribute<ComVisibleAttribute>());

            int objectCountBefore = reflection.ReadServerObjectCount();
            object snapshot = reflection.CreateStatusSnapshot(1);
            var delivered = CreateSignal<object>();

            object publisher = reflection.CreateLatestWinsStatusPublisher(
                value =>
                {
                    delivered.TrySetResult(value);
                    return Task.CompletedTask;
                });

            try
            {
                Assert.True(
                    reflection.PublishLatestWinsStatus(publisher, snapshot));

                Assert.Same(
                    snapshot,
                    await AwaitWithDeadlockGuard(delivered.Task));

                WaitForDrainToStop(reflection, publisher);
                Assert.Equal(
                    objectCountBefore,
                    reflection.ReadServerObjectCount());
            }
            finally
            {
                reflection.DisposeLatestWinsStatusPublisher(publisher);
            }
        }

        [Fact]
        public void Publish_NullSnapshot_Throws()
        {
            DriverReflection reflection = DriverReflection.Load();
            object publisher = reflection.CreateLatestWinsStatusPublisher(
                value => Task.CompletedTask);

            try
            {
                reflection.DisposeLatestWinsStatusPublisher(publisher);

                Assert.Throws<ArgumentNullException>(() =>
                    reflection.PublishLatestWinsStatus(publisher, null));
            }
            finally
            {
                reflection.DisposeLatestWinsStatusPublisher(publisher);
            }
        }

        [Fact]
        public void Constructor_NullDeliverAsync_Throws()
        {
            DriverReflection reflection = DriverReflection.Load();

            Assert.Throws<ArgumentNullException>(() =>
                reflection.CreateLatestWinsStatusPublisher(null));
        }

        private static TaskCompletionSource<T> CreateSignal<T>()
        {
            return new TaskCompletionSource<T>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task AwaitWithDeadlockGuard(Task task)
        {
            Task completed = await Task.WhenAny(
                    task,
                    Task.Delay(DeadlockGuardMilliseconds))
                .ConfigureAwait(false);

            Assert.Same(task, completed);
            await task.ConfigureAwait(false);
        }

        private static async Task<T> AwaitWithDeadlockGuard<T>(Task<T> task)
        {
            Task completed = await Task.WhenAny(
                    task,
                    Task.Delay(DeadlockGuardMilliseconds))
                .ConfigureAwait(false);

            Assert.Same(task, completed);
            return await task.ConfigureAwait(false);
        }

        private static void WaitForDrainToStop(
            DriverReflection reflection,
            object publisher)
        {
            bool stopped = SpinWait.SpinUntil(
                () => !reflection.ReadLatestWinsStatusPublisherDrainActive(
                    publisher),
                DeadlockGuardMilliseconds);

            Assert.True(stopped, "Publisher drain did not stop.");
        }

        private static object[] ReadDeliveries(List<object> deliveries)
        {
            lock (deliveries)
            {
                return deliveries.ToArray();
            }
        }

        private static void UpdateMaximum(ref int maximum, int value)
        {
            while (true)
            {
                int observed = Volatile.Read(ref maximum);

                if (value <= observed)
                {
                    return;
                }

                if (Interlocked.CompareExchange(
                        ref maximum,
                        value,
                        observed) == observed)
                {
                    return;
                }
            }
        }

        private static IEnumerable<Type> RelatedTypes(Type type)
        {
            yield return type;

            if (type.IsGenericType)
            {
                foreach (Type argument in type.GetGenericArguments())
                {
                    yield return argument;
                }
            }
        }

        private static bool IsForbiddenPublisherDependency(Type type)
        {
            string name = type.FullName ?? type.Name;

            return name.IndexOf(
                       "TelescopeHardware",
                       StringComparison.Ordinal) >= 0 ||
                   name.IndexOf(
                       "SupportStateProvider",
                       StringComparison.Ordinal) >= 0 ||
                   name.IndexOf(
                       "Lx200Protocol",
                       StringComparison.Ordinal) >= 0 ||
                   name.IndexOf(
                       "SerialTransport",
                       StringComparison.Ordinal) >= 0;
        }
    }
}
