using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using MTS3.Core.Communication;
using Xunit;

namespace MTS3.Core.Tests;

public sealed class SerialLoggingChannelContractTests
{
    [Fact]
    public void SerialTransportOptionsExposesSeparateWireTraceCallback()
    {
        PropertyInfo? property =
            typeof(SerialTransportOptions).GetProperty(
                "TraceWireMessage",
                BindingFlags.Instance |
                BindingFlags.Public);

        Assert.NotNull(property);
        Assert.Equal(
            typeof(Action<string>),
            property!.PropertyType);
        Assert.True(property.CanRead);
        Assert.True(property.CanWrite);
    }

    [Fact]
    public void SerialTransportCarriesSeparateWireTraceCallback()
    {
        string source =
            ReadCoreSource(
                "Communication",
                "SerialTransport.cs");

        Assert.Contains(
            "private readonly Action<string>? _traceWireMessage;",
            source);

        Assert.Contains(
            "_traceWireMessage = options.TraceWireMessage;",
            source);

        Assert.Matches(
            @"Action<string>\?\s+traceMessage\s*=\s*null\s*,\s*" +
            @"Action<string>\?\s+traceWireMessage\s*=\s*null",
            source);

        Assert.Contains(
            "_traceWireMessage = traceWireMessage;",
            source);

        Assert.Contains(
            "private void TraceWireMessage(string message)",
            source);

        Assert.Contains(
            "_traceWireMessage(message);",
            source);
    }

    [Fact]
    public void RawPayloadsUseWireTraceAndDiagnosticsRemainNormal()
    {
        string source =
            ReadCoreSource(
                "Communication",
                "SerialTransport.cs");

        string[] normalInvocations =
            ExtractInvocations(
                source,
                "TraceMessage");

        string[] wireInvocations =
            ExtractInvocations(
                source,
                "TraceWireMessage");

        string[] rawOnNormal =
            normalInvocations
                .Where(IsRawSerialPayload)
                .ToArray();

        string[] rawOnWire =
            wireInvocations
                .Where(IsRawSerialPayload)
                .ToArray();

        Assert.Empty(rawOnNormal);

        Assert.Equal(
            12,
            rawOnWire.Length);

        Assert.True(
            normalInvocations.Any(
                body =>
                    body.Contains(
                        "TX timeout.",
                        StringComparison.Ordinal)),
            "TX timeout diagnostics must remain on TraceMessage.");

        Assert.True(
            normalInvocations.Any(
                body =>
                    body.Contains(
                        "RX timeout after",
                        StringComparison.Ordinal)),
            "RX timeout diagnostics must remain on TraceMessage.");

        Assert.True(
            normalInvocations.Any(
                body =>
                    body.Contains(
                        "RX recovery timeout.",
                        StringComparison.Ordinal)),
            "RX recovery diagnostics must remain on TraceMessage.");

        Assert.True(
            normalInvocations.Any(
                body =>
                    body.Contains(
                        "RX failed with an I/O error.",
                        StringComparison.Ordinal)),
            "RX I/O diagnostics must remain on TraceMessage.");
    }

    private static bool IsRawSerialPayload(
        string invocationBody)
    {
        return
            invocationBody.Contains(
                "\"TX:",
                StringComparison.Ordinal) ||
            invocationBody.Contains(
                "\"RX:",
                StringComparison.Ordinal) ||
            invocationBody.Contains(
                "\"RX (late):",
                StringComparison.Ordinal) ||
            invocationBody.Contains(
                "\"RX (late remainder):",
                StringComparison.Ordinal);
    }

    private static string[] ExtractInvocations(
        string source,
        string methodName)
    {
        string pattern =
            @"(?s)\b" +
            Regex.Escape(methodName) +
            @"\s*\((?<body>.*?)\);";

        return
            Regex.Matches(
                    source,
                    pattern)
                .Cast<Match>()
                .Select(
                    match =>
                        match.Groups["body"].Value)
                .ToArray();
    }

    private static string ReadCoreSource(
        params string[] relativeParts)
    {
        DirectoryInfo? directory =
            new DirectoryInfo(
                AppContext.BaseDirectory);

        while (directory != null)
        {
            string candidate =
                Path.Combine(
                    directory.FullName,
                    "src",
                    "MTS3.Core");

            foreach (string part in relativeParts)
            {
                candidate =
                    Path.Combine(
                        candidate,
                        part);
            }

            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            directory =
                directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not locate MTS3.Core source.");
    }
}