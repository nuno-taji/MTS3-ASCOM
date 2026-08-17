using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SupportEventHistoryTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private static readonly Type EventRecordType =
            RequireType(
                "ASCOM.LocalServer.Support.SupportEventRecord");

        private static readonly Type EventHistoryType =
            RequireType(
                "ASCOM.LocalServer.Support.SupportEventHistory");

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Constructor_InvalidCapacity_Throws(int capacity)
        {
            ConstructorInfo constructor = RequireConstructor(
                EventHistoryType,
                typeof(int));

            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(
                    () => constructor.Invoke(
                        new object[] { capacity }));

            Assert.IsType<ArgumentOutOfRangeException>(
                exception.InnerException);
        }

        [Fact]
        public void Snapshot_EmptyHistory_ReturnsEmptyCopy()
        {
            object history = CreateHistory(3);

            Array first = Snapshot(history);
            Array second = Snapshot(history);

            Assert.Empty(first);
            Assert.Empty(second);
            Assert.NotSame(first, second);
        }

        [Fact]
        public void Snapshot_BelowCapacity_PreservesInsertionOrder()
        {
            object history = CreateHistory(4);

            Add(history, CreateRecord(1, "Connection", "first"));
            Add(history, CreateRecord(2, "Motion", "second"));
            Add(history, CreateRecord(3, "Safety", "third"));

            Array snapshot = Snapshot(history);

            Assert.Equal(3, snapshot.Length);
            AssertRecord(snapshot.GetValue(0)!, 1, "Connection", "first");
            AssertRecord(snapshot.GetValue(1)!, 2, "Motion", "second");
            AssertRecord(snapshot.GetValue(2)!, 3, "Safety", "third");
        }

        [Fact]
        public void Add_AtCapacity_OverwritesOldestRecord()
        {
            object history = CreateHistory(3);

            Add(history, CreateRecord(1, "Test", "first"));
            Add(history, CreateRecord(2, "Test", "second"));
            Add(history, CreateRecord(3, "Test", "third"));
            Add(history, CreateRecord(4, "Test", "fourth"));

            Array snapshot = Snapshot(history);

            Assert.Equal(3, snapshot.Length);
            Assert.Equal("second", ReadProperty<string>(
                snapshot.GetValue(0)!, "Code"));
            Assert.Equal("third", ReadProperty<string>(
                snapshot.GetValue(1)!, "Code"));
            Assert.Equal("fourth", ReadProperty<string>(
                snapshot.GetValue(2)!, "Code"));
        }

        [Fact]
        public void Snapshot_ReturnsIndependentBackingArray()
        {
            object history = CreateHistory(2);
            Add(history, CreateRecord(1, "Test", "original"));

            Array first = Snapshot(history);
            first.SetValue(
                CreateRecord(2, "Test", "replacement"),
                0);

            Array second = Snapshot(history);

            Assert.NotSame(first, second);
            Assert.Equal(
                "original",
                ReadProperty<string>(second.GetValue(0)!, "Code"));
        }

        [Fact]
        public async Task AddAndSnapshot_AreSafeWhenConcurrent()
        {
            const int capacity = 32;
            const int recordCount = 1000;
            object history = CreateHistory(capacity);

            using (var start = new ManualResetEventSlim(false))
            {
                Task writer = Task.Run(() =>
                {
                    start.Wait();

                    for (int marker = 0;
                         marker < recordCount;
                         marker++)
                    {
                        Add(
                            history,
                            CreateRecord(
                                marker,
                                "Concurrent",
                                marker.ToString()));
                    }
                });

                Task reader = Task.Run(() =>
                {
                    start.Wait();

                    for (int iteration = 0;
                         iteration < recordCount;
                         iteration++)
                    {
                        Array snapshot = Snapshot(history);
                        Assert.InRange(
                            snapshot.Length,
                            0,
                            capacity);

                        foreach (object? record in snapshot)
                        {
                            Assert.NotNull(record);
                        }
                    }
                });

                start.Set();
                await Task.WhenAll(writer, reader);
            }

            Array finalSnapshot = Snapshot(history);
            Assert.Equal(capacity, finalSnapshot.Length);

            for (int index = 0; index < capacity; index++)
            {
                Assert.Equal(
                    (recordCount - capacity + index).ToString(),
                    ReadProperty<string>(
                        finalSnapshot.GetValue(index)!,
                        "Code"));
            }
        }

        [Fact]
        public void AddIncident_CapturesHistoryBeforeAppend()
        {
            object history = CreateHistory(3);

            Add(history, CreateRecord(1, "Connection", "first"));
            Add(history, CreateRecord(2, "GOTO", "second"));
            Add(history, CreateRecord(3, "MoveAxis", "third"));

            AddIncident(
                history,
                4,
                "incident");

            Array snapshot = Snapshot(history);

            Assert.Equal(
                "second",
                ReadProperty<string>(
                    snapshot.GetValue(0)!,
                    "Code"));
            Assert.Equal(
                "third",
                ReadProperty<string>(
                    snapshot.GetValue(1)!,
                    "Code"));
            Assert.Equal(
                "incident",
                ReadProperty<string>(
                    snapshot.GetValue(2)!,
                    "Code"));

            Assert.Null(
                ReadPropertyValue(
                    snapshot.GetValue(0)!,
                    "BeforeIncident"));

            Array beforeIncident =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        snapshot.GetValue(2)!,
                        "BeforeIncident"));

            Assert.Equal(3, beforeIncident.Length);
            AssertRecord(
                beforeIncident.GetValue(0)!,
                1,
                "Connection",
                "first");
            AssertRecord(
                beforeIncident.GetValue(1)!,
                2,
                "GOTO",
                "second");
            AssertRecord(
                beforeIncident.GetValue(2)!,
                3,
                "MoveAxis",
                "third");
        }

        [Fact]
        public void AddIncident_EmptyHistory_CapturesEmptyBeforeIncident()
        {
            object history = CreateHistory(3);

            AddIncident(
                history,
                1,
                "incident");

            Array snapshot = Snapshot(history);
            Assert.Single(snapshot);

            Array beforeIncident =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        snapshot.GetValue(0)!,
                        "BeforeIncident"));

            Assert.Empty(beforeIncident);
        }

        [Fact]
        public void BeforeIncident_ReturnsIndependentArray()
        {
            object history = CreateHistory(3);

            Add(history, CreateRecord(1, "Connection", "first"));
            AddIncident(
                history,
                2,
                "incident");

            object incident =
                Snapshot(history).GetValue(1)!;

            Array first =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        incident,
                        "BeforeIncident"));

            first.SetValue(null, 0);

            Array second =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        incident,
                        "BeforeIncident"));

            Assert.NotSame(first, second);
            Assert.Single(second);
            AssertRecord(
                second.GetValue(0)!,
                1,
                "Connection",
                "first");
        }

        [Fact]
        public void SnapshotAfterIncident_ReturnsFollowingEventsInOrder()
        {
            object history = CreateHistory(5);

            Add(history, CreateRecord(1, "Connection", "before"));
            AddIncident(history, 2, "incident");

            object incident =
                Snapshot(history).GetValue(1)!;

            Add(history, CreateRecord(3, "GOTO", "Stopping"));
            Add(history, CreateRecord(4, "GOTO", "Idle"));
            Add(history, CreateRecord(5, "Connection", "Disconnected"));

            Array afterIncident =
                Assert.IsAssignableFrom<Array>(
                    SnapshotAfterIncident(
                        history,
                        incident));

            Assert.Equal(3, afterIncident.Length);
            AssertRecord(
                afterIncident.GetValue(0)!,
                3,
                "GOTO",
                "Stopping");
            AssertRecord(
                afterIncident.GetValue(1)!,
                4,
                "GOTO",
                "Idle");
            AssertRecord(
                afterIncident.GetValue(2)!,
                5,
                "Connection",
                "Disconnected");
        }

        [Fact]
        public void SnapshotAfterIncident_RetainedIncidentAfterWrap_ReturnsAllFollowingEvents()
        {
            object history = CreateHistory(4);

            Add(history, CreateRecord(1, "Connection", "before"));
            AddIncident(history, 2, "incident");

            object incident =
                Snapshot(history).GetValue(1)!;

            Add(history, CreateRecord(3, "GOTO", "Stopping"));
            Add(history, CreateRecord(4, "GOTO", "Idle"));

            // Overwrite only the event that preceded the Incident.
            Add(history, CreateRecord(5, "Connection", "Disconnected"));

            Array current = Snapshot(history);

            Assert.Same(
                incident,
                current.GetValue(0));

            Array afterIncident =
                Assert.IsAssignableFrom<Array>(
                    SnapshotAfterIncident(
                        history,
                        incident));

            Assert.Equal(3, afterIncident.Length);
            AssertRecord(
                afterIncident.GetValue(0)!,
                3,
                "GOTO",
                "Stopping");
            AssertRecord(
                afterIncident.GetValue(1)!,
                4,
                "GOTO",
                "Idle");
            AssertRecord(
                afterIncident.GetValue(2)!,
                5,
                "Connection",
                "Disconnected");
        }

        [Fact]
        public void SnapshotAfterIncident_LatestIncident_ReturnsEmptyArray()
        {
            object history = CreateHistory(3);

            AddIncident(history, 1, "incident");

            object incident =
                Snapshot(history).GetValue(0)!;

            Array afterIncident =
                Assert.IsAssignableFrom<Array>(
                    SnapshotAfterIncident(
                        history,
                        incident));

            Assert.Empty(afterIncident);
        }

        [Fact]
        public void SnapshotAfterIncident_OverwrittenIncident_ReturnsNull()
        {
            object history = CreateHistory(2);

            AddIncident(history, 1, "incident");

            object incident =
                Snapshot(history).GetValue(0)!;

            Add(history, CreateRecord(2, "GOTO", "Stopping"));
            Add(history, CreateRecord(3, "GOTO", "Idle"));

            Assert.Null(
                SnapshotAfterIncident(
                    history,
                    incident));
        }

        private static object CreateHistory(int capacity)
        {
            return RequireConstructor(
                    EventHistoryType,
                    typeof(int))
                .Invoke(new object[] { capacity }) ??
                throw new InvalidOperationException(
                    "SupportEventHistory construction returned null.");
        }

        private static object CreateRecord(
            int marker,
            string category,
            string code)
        {
            return RequireConstructor(
                    EventRecordType,
                    typeof(DateTime),
                    typeof(string),
                    typeof(string),
                    typeof(string))
                .Invoke(new object?[]
                {
                    new DateTime(
                        2026,
                        1,
                        1,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc)
                        .AddSeconds(marker),
                    category,
                    code,
                    marker == 1 ? null : "detail-" + marker
                }) ??
                throw new InvalidOperationException(
                    "SupportEventRecord construction returned null.");
        }

        private static void Add(object history, object record)
        {
            MethodInfo method = RequireMethod(
                EventHistoryType,
                "Add");

            method.Invoke(history, new[] { record });
        }

        private static void AddIncident(
            object history,
            int marker,
            string code)
        {
            MethodInfo method = RequireMethod(
                EventHistoryType,
                "AddIncident");

            method.Invoke(
                history,
                new object?[]
                {
                    new DateTime(
                        2026,
                        1,
                        1,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc)
                        .AddSeconds(marker),
                    code,
                    "incident-detail-" + marker,
                    null
                });
        }

        private static object? SnapshotAfterIncident(
            object history,
            object incident)
        {
            MethodInfo method = RequireMethod(
                EventHistoryType,
                "SnapshotAfterIncident");

            return method.Invoke(
                history,
                new[] { incident });
        }

        private static Array Snapshot(object history)
        {
            MethodInfo method = RequireMethod(
                EventHistoryType,
                "Snapshot");

            return Assert.IsAssignableFrom<Array>(
                method.Invoke(history, null));
        }

        private static void AssertRecord(
            object record,
            int marker,
            string category,
            string code)
        {
            Assert.Equal(
                new DateTime(
                    2026,
                    1,
                    1,
                    0,
                    0,
                    0,
                    DateTimeKind.Utc)
                    .AddSeconds(marker),
                ReadProperty<DateTime>(record, "CapturedUtc"));
            Assert.Equal(
                category,
                ReadProperty<string>(record, "Category"));
            Assert.Equal(
                code,
                ReadProperty<string>(record, "Code"));

            if (marker == 1)
            {
                Assert.Null(ReadPropertyValue(record, "Detail"));
            }
            else
            {
                Assert.Equal(
                    "detail-" + marker,
                    ReadProperty<string>(record, "Detail"));
            }
        }

        private static T ReadProperty<T>(
            object instance,
            string propertyName)
        {
            return Assert.IsType<T>(
                ReadPropertyValue(instance, propertyName));
        }

        private static object? ReadPropertyValue(
            object instance,
            string propertyName)
        {
            PropertyInfo? property =
                instance.GetType().GetProperty(
                    propertyName,
                    InstanceMemberFlags);

            Assert.NotNull(property);
            return property!.GetValue(instance);
        }

        private static Type RequireType(string fullName)
        {
            Type? type = DriverReflection
                .Load()
                .DriverAssembly
                .GetType(fullName, false);

            Assert.NotNull(type);
            return type!;
        }

        private static ConstructorInfo RequireConstructor(
            Type type,
            params Type[] parameterTypes)
        {
            ConstructorInfo? constructor = type.GetConstructor(
                InstanceMemberFlags,
                null,
                parameterTypes,
                null);

            Assert.NotNull(constructor);
            return constructor!;
        }

        private static MethodInfo RequireMethod(
            Type type,
            string methodName)
        {
            MethodInfo? method = type.GetMethod(
                methodName,
                InstanceMemberFlags);

            Assert.NotNull(method);
            return method!;
        }
    }
}
