using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class CenterAutoLaunchWiringTests
    {
        private const string ServerTypeName =
            "ASCOM.LocalServer.Server";

        private const string DiagnosticEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents";

        [Fact]
        public void
            HardwareConnectionHandler_GatesBeforeCenterLaunch()
        {
            Type serverType =
                LoadServerType();

            MethodInfo handler =
                RequireMethod(
                    serverType,
                    "HandleHardwareConnectionChanged",
                    typeof(void),
                    typeof(bool));

            RequireMethod(
                serverType,
                "TryBeginCenterAutoLaunch",
                typeof(bool),
                typeof(bool));

            RequireMethod(
                serverType,
                "TryLaunchCenter",
                typeof(void));

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    handler);

            int gateCall =
                RequireInstruction(
                    instructions,
                    ServerTypeName,
                    "TryBeginCenterAutoLaunch");

            int launchCall =
                RequireInstruction(
                    instructions,
                    ServerTypeName,
                    "TryLaunchCenter");

            Assert.True(
                gateCall <
                launchCall);
        }

        [Fact]
        public void
            Main_SubscribesBeforeClassFactoryExposureAndUnsubscribesAfterMessageLoop()
        {
            Type serverType =
                LoadServerType();

            MethodInfo main =
                RequireMethod(
                    serverType,
                    "Main",
                    typeof(void),
                    typeof(string[]));

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    main);

            int subscribe =
                RequireInstruction(
                    instructions,
                    DiagnosticEventsTypeName,
                    "add_HardwareConnectionChanged");

            int registerClassFactories =
                RequireInstruction(
                    instructions,
                    ServerTypeName,
                    "RegisterClassFactories");

            int applicationRun =
                RequireInstruction(
                    instructions,
                    "System.Windows.Forms.Application",
                    "Run");

            int unsubscribe =
                RequireInstruction(
                    instructions,
                    DiagnosticEventsTypeName,
                    "remove_HardwareConnectionChanged");

            Assert.True(
                subscribe <
                registerClassFactories);

            Assert.True(
                applicationRun <
                unsubscribe);
        }

        [Fact]
        public void
            CenterLaunch_UsesCurrentSessionSiblingExecutableAndFailOpenBoundary()
        {
            Type serverType =
                LoadServerType();

            MethodInfo launch =
                RequireMethod(
                    serverType,
                    "TryLaunchCenter",
                    typeof(void));

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    launch);

            RequireInstruction(
                instructions,
                "System.Diagnostics.Process",
                "GetCurrentProcess");

            RequireInstruction(
                instructions,
                "System.Diagnostics.Process",
                "GetProcessesByName");

            int sessionIdReferenceCount =
                instructions.Count(
                    instruction =>
                        string.Equals(
                            instruction.Method.DeclaringType?.FullName,
                            "System.Diagnostics.Process",
                            StringComparison.Ordinal) &&
                        string.Equals(
                            instruction.Method.Name,
                            "get_SessionId",
                            StringComparison.Ordinal));

            Assert.True(
                sessionIdReferenceCount >= 2,
                "Center launch must compare the current process session " +
                "with candidate Center process sessions.");

            RequireInstruction(
                instructions,
                "System.Windows.Forms.Application",
                "get_StartupPath");

            RequireInstruction(
                instructions,
                "System.IO.Path",
                "Combine");

            RequireInstruction(
                instructions,
                "System.IO.File",
                "Exists");

            RequireInstruction(
                instructions,
                "System.Diagnostics.Process",
                "Start");

            MethodBody body =
                launch.GetMethodBody();

            if (body == null)
            {
                throw new XunitException(
                    "TryLaunchCenter has no readable method body.");
            }

            Assert.Contains(
                body.ExceptionHandlingClauses,
                clause =>
                    clause.Flags ==
                        ExceptionHandlingClauseOptions.Clause &&
                    clause.CatchType ==
                        typeof(Exception));
        }

        private static Type LoadServerType()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            return
                reflection.DriverAssembly.GetType(
                    ServerTypeName,
                    true);
        }

        private static MethodInfo RequireMethod(
            Type type,
            string methodName,
            Type returnType,
            params Type[] parameterTypes)
        {
            MethodInfo method =
                type.GetMethod(
                    methodName,
                    BindingFlags.Static |
                    BindingFlags.NonPublic,
                    null,
                    parameterTypes,
                    null);

            if (method == null)
            {
                throw new XunitException(
                    $"'{type.FullName}.{methodName}' was not found.");
            }

            Assert.Equal(
                returnType,
                method.ReturnType);

            return method;
        }

        private static int RequireInstruction(
            IReadOnlyList<ResolvedInstruction> instructions,
            string declaringTypeName,
            string methodName)
        {
            ResolvedInstruction[] matches =
                instructions
                    .Where(
                        instruction =>
                            string.Equals(
                                instruction.Method.DeclaringType?.FullName,
                                declaringTypeName,
                                StringComparison.Ordinal) &&
                            string.Equals(
                                instruction.Method.Name,
                                methodName,
                                StringComparison.Ordinal))
                    .ToArray();

            if (matches.Length == 0)
            {
                throw new XunitException(
                    $"No IL reference to " +
                    $"'{declaringTypeName}.{methodName}' was found.");
            }

            return
                matches
                    .OrderBy(
                        match =>
                            match.Offset)
                    .First()
                    .Offset;
        }

        private static IReadOnlyList<ResolvedInstruction>
            ReadResolvedInstructions(
                MethodInfo method)
        {
            MethodBody body =
                method.GetMethodBody();

            if (body == null)
            {
                throw new XunitException(
                    $"'{method.Name}' has no readable method body.");
            }

            byte[] il =
                body.GetILAsByteArray();

            if (il == null)
            {
                throw new XunitException(
                    $"'{method.Name}' has no readable IL.");
            }

            var result =
                new List<ResolvedInstruction>();

            for (
                int index = 0;
                index < il.Length;
                index++)
            {
                int opcode;
                int tokenOffset;

                if (
                    il[index] == 0x28 ||
                    il[index] == 0x6F ||
                    il[index] == 0x73)
                {
                    opcode =
                        il[index];

                    tokenOffset =
                        index + 1;
                }
                else if (
                    index + 1 < il.Length &&
                    il[index] == 0xFE &&
                    il[index + 1] == 0x06)
                {
                    opcode =
                        0xFE06;

                    tokenOffset =
                        index + 2;
                }
                else
                {
                    continue;
                }

                if (tokenOffset + 4 > il.Length)
                {
                    continue;
                }

                int metadataToken =
                    BitConverter.ToInt32(
                        il,
                        tokenOffset);

                MethodBase resolvedMethod;

                try
                {
                    resolvedMethod =
                        method.Module.ResolveMethod(
                            metadataToken);
                }
                catch
                {
                    continue;
                }

                if (resolvedMethod == null)
                {
                    continue;
                }

                result.Add(
                    new ResolvedInstruction(
                        index,
                        opcode,
                        resolvedMethod));
            }

            return result;
        }

        private sealed class ResolvedInstruction
        {
            internal ResolvedInstruction(
                int offset,
                int opcode,
                MethodBase method)
            {
                Offset =
                    offset;

                OpCode =
                    opcode;

                Method =
                    method;
            }

            internal int Offset { get; }

            internal int OpCode { get; }

            internal MethodBase Method { get; }
        }
    }
}