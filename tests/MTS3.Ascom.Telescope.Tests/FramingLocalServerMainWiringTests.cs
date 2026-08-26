using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingLocalServerMainWiringTests
    {
        private const string ServerTypeName =
            "ASCOM.LocalServer.Server";

        private const string SupportBridgeTypeName =
            "ASCOM.LocalServer.Support.SupportBridge";

        private const string TelescopeHardwareTypeName =
            "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware";

        [Fact]
        public void Main_InstallsFramingSynchronizationContextBeforeClassFactories()
        {
            DriverReflection.Load();

            MethodInfo main =
                RequireMain();

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    main);

            int synchronizationContextCreate =
                RequireInstruction(
                    instructions,
                    0x73,
                    "System.Windows.Forms.WindowsFormsSynchronizationContext",
                    ".ctor");

            int setSynchronizationContext =
                RequireInstruction(
                    instructions,
                    0x28,
                    "System.Threading.SynchronizationContext",
                    "SetSynchronizationContext");

            int registerClassFactories =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "RegisterClassFactories");

            int supportBridgeCreate =
                RequireInstruction(
                    instructions,
                    0x73,
                    SupportBridgeTypeName,
                    ".ctor");

            Assert.True(
                synchronizationContextCreate <
                setSynchronizationContext);

            Assert.True(
                setSynchronizationContext <
                registerClassFactories);

            Assert.True(
                registerClassFactories <
                supportBridgeCreate);
        }

        [Fact]
        public void Main_WiresStopProgressRequestBeforeFramingEndpointExposure()
        {
            DriverReflection.Load();

            MethodInfo main =
                RequireMain();

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    main);

            int supportBridgeCreate =
                RequireInstruction(
                    instructions,
                    0x73,
                    SupportBridgeTypeName,
                    ".ctor");

            int createProgressRequest =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "CreateFramingStopProgressRequest");

            int createBridge =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "CreateFramingControlBridge");

            int progressDelegate =
                RequireInstruction(
                    instructions,
                    0xFE06,
                    TelescopeHardwareTypeName,
                    "ProgressFramingStop");

            int createTimer =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "CreateFramingStopProgressTimer");

            int activate =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "TryActivateFramingControlBridge");

            int applicationRun =
                RequireInstruction(
                    instructions,
                    0x28,
                    "System.Windows.Forms.Application",
                    "Run");

            Assert.True(
                supportBridgeCreate <
                createProgressRequest);

            Assert.True(
                createProgressRequest <
                createBridge);

            Assert.True(
                createBridge <
                progressDelegate);

            Assert.True(
                progressDelegate <
                createTimer);

            Assert.True(
                createTimer <
                activate);

            Assert.True(
                activate <
                applicationRun);
        }
        [Fact]
        public void Main_ShutdownDisposesFramingBeforeSupportAndClassFactories()
        {
            DriverReflection.Load();

            MethodInfo main =
                RequireMain();

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    main);

            int applicationRun =
                RequireInstruction(
                    instructions,
                    0x28,
                    "System.Windows.Forms.Application",
                    "Run");

            int disposeFraming =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "DisposeFramingControlResources");

            int supportDispose =
                RequireAnyInstruction(
                    instructions,
                    new[]
                    {
                        0x28,
                        0x6F
                    },
                    SupportBridgeTypeName,
                    "Dispose");

            int revokeClassFactories =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "RevokeClassFactories");

            Assert.True(
                applicationRun <
                disposeFraming);

            Assert.True(
                disposeFraming <
                supportDispose);

            Assert.True(
                supportDispose <
                revokeClassFactories);
        }

        [Fact]
        public void
            Main_UsesWatchdogLifecycleAwareFramingBridgeComposition()
        {
            DriverReflection.Load();

            MethodInfo main =
                RequireMain();

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    main);

            int createBridge =
                RequireInstructionWithParameterCount(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "CreateFramingControlBridge",
                    3);

            int createWatchdog =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "CreateFramingHeartbeatWatchdogTimer");

            Assert.True(
                createBridge <
                createWatchdog);
        }
        [Fact]
        public void Main_CreatesWatchdogBeforeThreeArgumentActivation()
        {
            DriverReflection.Load();

            MethodInfo main =
                RequireMain();

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    main);

            int createWatchdog =
                RequireInstruction(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "CreateFramingHeartbeatWatchdogTimer");

            int activate =
                RequireInstructionWithParameterCount(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "TryActivateFramingControlBridge",
                    3);

            int applicationRun =
                RequireInstruction(
                    instructions,
                    0x28,
                    "System.Windows.Forms.Application",
                    "Run");

            Assert.True(
                createWatchdog <
                activate);

            Assert.True(
                activate <
                applicationRun);
        }

        [Fact]
        public void Main_ShutdownUsesThreeArgumentFramingDispose()
        {
            DriverReflection.Load();

            MethodInfo main =
                RequireMain();

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    main);

            int applicationRun =
                RequireInstruction(
                    instructions,
                    0x28,
                    "System.Windows.Forms.Application",
                    "Run");

            int disposeFraming =
                RequireInstructionWithParameterCount(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "DisposeFramingControlResources",
                    3);

            int supportDispose =
                RequireAnyInstruction(
                    instructions,
                    new[]
                    {
                        0x28,
                        0x6F
                    },
                    SupportBridgeTypeName,
                    "Dispose");

            Assert.True(
                applicationRun <
                disposeFraming);

            Assert.True(
                disposeFraming <
                supportDispose);
        }

        [Fact]
        public void
            Main_WiresRetainedFinalDisconnectResolverAndExitRecheckIntoExistingWatchdog()
        {
            DriverReflection.Load();

            MethodInfo main =
                RequireMain();

            IReadOnlyList<ResolvedInstruction> instructions =
                ReadResolvedInstructions(
                    main);

            int resolverDelegate =
                RequireInstruction(
                    instructions,
                    0xFE06,
                    TelescopeHardwareTypeName,
                    "TryResolveRetainedFramingFinalDisconnectSafetyStop");

            int exitRecheckDelegate =
                RequireInstruction(
                    instructions,
                    0xFE06,
                    ServerTypeName,
                    "ExitIf");

            int createWatchdog =
                RequireInstructionWithParameterCount(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "CreateFramingHeartbeatWatchdogTimer",
                    3);

            int activate =
                RequireInstructionWithParameterCount(
                    instructions,
                    0x28,
                    ServerTypeName,
                    "TryActivateFramingControlBridge",
                    3);

            Assert.True(
                resolverDelegate <
                    createWatchdog);

            Assert.True(
                exitRecheckDelegate <
                    createWatchdog);

            Assert.True(
                createWatchdog <
                    activate);
        }
        private static int RequireInstructionWithParameterCount(
            IReadOnlyList<ResolvedInstruction> instructions,
            int opcode,
            string declaringTypeName,
            string methodName,
            int parameterCount)
        {
            ResolvedInstruction[] matches =
                instructions
                    .Where(
                        instruction =>
                            instruction.OpCode == opcode &&
                            string.Equals(
                                instruction.Method.DeclaringType?.FullName,
                                declaringTypeName,
                                StringComparison.Ordinal) &&
                            string.Equals(
                                instruction.Method.Name,
                                methodName,
                                StringComparison.Ordinal) &&
                            instruction.Method.GetParameters().Length ==
                                parameterCount)
                    .ToArray();

            if (matches.Length != 1)
            {
                throw new XunitException(
                    $"Expected exactly one IL reference to " +
                    $"'{declaringTypeName}.{methodName}' with " +
                    $"{parameterCount} parameters, but found " +
                    $"{matches.Length}.");
            }

            return matches[0].Offset;
        }

        private static MethodInfo RequireMain()
        {
            Type serverType =
                RequireLoadedType(
                    ServerTypeName);

            MethodInfo? method =
                serverType.GetMethod(
                    "Main",
                    BindingFlags.Static |
                    BindingFlags.NonPublic,
                    null,
                    new[]
                    {
                        typeof(string[])
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    "ASCOM.LocalServer.Server.Main(string[]) was not found.");
            }

            if (method.GetMethodBody() == null)
            {
                throw new XunitException(
                    "Server.Main has no readable method body.");
            }

            return method;
        }

        private static IReadOnlyList<ResolvedInstruction>
            ReadResolvedInstructions(
                MethodInfo method)
        {
            MethodBody? body =
                method.GetMethodBody();

            if (body == null)
            {
                throw new XunitException(
                    "Method body was unavailable.");
            }

            byte[]? il =
                body.GetILAsByteArray();

            if (il == null)
            {
                throw new XunitException(
                    "Method IL was unavailable.");
            }

            var result =
                new List<ResolvedInstruction>();

            for (int i = 0;
                 i < il.Length;
                 i++)
            {
                int opcode;
                int tokenOffset;

                if (il[i] == 0x28 ||
                    il[i] == 0x6F ||
                    il[i] == 0x73)
                {
                    opcode =
                        il[i];

                    tokenOffset =
                        i + 1;
                }
                else if (i + 1 < il.Length &&
                         il[i] == 0xFE &&
                         il[i + 1] == 0x06)
                {
                    opcode =
                        0xFE06;

                    tokenOffset =
                        i + 2;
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

                MethodBase? resolved;

                try
                {
                    resolved =
                        method.Module.ResolveMethod(
                            metadataToken);
                }
                catch
                {
                    continue;
                }

                if (resolved == null)
                {
                    continue;
                }

                result.Add(
                    new ResolvedInstruction(
                        i,
                        opcode,
                        resolved));
            }

            return result;
        }

        private static int RequireInstruction(
            IReadOnlyList<ResolvedInstruction> instructions,
            int opcode,
            string declaringTypeName,
            string methodName)
        {
            return
                RequireAnyInstruction(
                    instructions,
                    new[]
                    {
                        opcode
                    },
                    declaringTypeName,
                    methodName);
        }

        private static int RequireAnyInstruction(
            IReadOnlyList<ResolvedInstruction> instructions,
            int[] opcodes,
            string declaringTypeName,
            string methodName)
        {
            ResolvedInstruction[] matches =
                instructions
                    .Where(
                        instruction =>
                            opcodes.Contains(
                                instruction.OpCode) &&
                            string.Equals(
                                instruction.Method.DeclaringType?.FullName,
                                declaringTypeName,
                                StringComparison.Ordinal) &&
                            string.Equals(
                                instruction.Method.Name,
                                methodName,
                                StringComparison.Ordinal))
                    .ToArray();

            if (matches.Length != 1)
            {
                throw new XunitException(
                    $"Expected exactly one IL reference to " +
                    $"'{declaringTypeName}.{methodName}', " +
                    $"but found {matches.Length}.");
            }

            return matches[0].Offset;
        }

        private static Type RequireLoadedType(
            string fullName)
        {
            Type? type =
                AppDomain
                    .CurrentDomain
                    .GetAssemblies()
                    .Select(
                        assembly =>
                            assembly.GetType(
                                fullName,
                                false))
                    .FirstOrDefault(
                        candidate =>
                            candidate != null);

            if (type == null)
            {
                throw new XunitException(
                    $"Required type '{fullName}' was not loaded.");
            }

            return type;
        }

        private sealed class ResolvedInstruction
        {
            internal ResolvedInstruction(
                int offset,
                int opCode,
                MethodBase method)
            {
                Offset =
                    offset;

                OpCode =
                    opCode;

                Method =
                    method;
            }

            internal int Offset { get; }

            internal int OpCode { get; }

            internal MethodBase Method { get; }
        }
    }
}
