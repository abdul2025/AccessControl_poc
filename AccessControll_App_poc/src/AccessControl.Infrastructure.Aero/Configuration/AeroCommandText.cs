using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using AccessControl.Infrastructure.Aero.Commands;
using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Configuration;

/// <summary>
/// Writes a wrapper structure in HID string form ("108 0 1 0 3 0 90 0 0"): the command number followed by the
/// structure's fields in declaration order, arrays expanded. The text is read from the structure that is sent, so the
/// Commands page can never show different values from the ones the Gateway posts.
/// </summary>
/// <remarks>
/// The text stops at the last field documented in HID's string examples (Getting Started ch. 04, aero_config_files).
/// Newer wrapper fields after it (e.g. <c>nSioNextIn</c> on 109, the extended-feature block on 115) stay at their
/// default 0 in the structure. A missing field means the wrapper changed and throws, which surfaces as a compile error.
/// </remarks>
internal static class AeroCommandText
{
    private static readonly IReadOnlyDictionary<AeroCommand, string> LastTextField = new Dictionary<AeroCommand, string>
    {
        [AeroCommand.ScpDeviceSpecification] = nameof(CC_SCP_SCP.nLanguages),
        [AeroCommand.AccessDatabaseSpecification] = nameof(CC_SCP_ADBS.adbFlags),
        [AeroCommand.DaylightSavingTimeConfiguration] = nameof(CC_SCP_DAYLIGHT.nESs),
        [AeroCommand.TimeSet] = nameof(CC_TIME.scp_number),  // custom_time 0 = host time at sending; HID writes "302 <scp>"
        [AeroCommand.SetTransactionLogIndex] = nameof(CC_TRANINDEX.tran_index),
        [AeroCommand.SioDriver] = nameof(CC_MSP1.nDialect),
        [AeroCommand.Sio] = nameof(CC_SIO.flags),
        [AeroCommand.Input] = nameof(CC_IP.hold_time),
        [AeroCommand.Output] = nameof(CC_OP.mode),
        [AeroCommand.Reader] = nameof(CC_RDR.device_id),
        [AeroCommand.MonitorPoint] = nameof(CC_MP.delay_exit),
        [AeroCommand.ControlPoint] = nameof(CC_CP.dflt_pulse),
        [AeroCommand.AccessControlReader] = nameof(CC_ACR.nAuthModFlags),
        [AeroCommand.AcrMode] = nameof(CC_ACRMODE.acr_mode),  // HID: "308 <scp> <acr> <mode>"
        // 1102: then the Wiegand block of the arg union (SDK §8.7.1) — see Format.
        [AeroCommand.CardFormatter] = nameof(CC_SCP_CFMT.function_id),
        // Verify / finish (SDK §14.7, §14.9, §5.7): "1851 <scp> 0 1", "1853 <scp> 3 6 7 8" (only the listed IDs), "211 <scp> 0 4".
        [AeroCommand.MemoryRead] = nameof(CC_READ.nCount),
        [AeroCommand.StructureStatusRequest] = nameof(CC_STRSRQ.nListLength),
        [AeroCommand.DualPortControl] = nameof(CC_DUALPORTCONTROL.command),
    };

    private static readonly ConcurrentDictionary<(Type, AeroCommand), FieldInfo[]> FieldCache = new();

    public static string Format(AeroCommand command, IConfigCommand payload)
    {
        var fields = FieldCache.GetOrAdd((payload.GetType(), command), key => TextFields(key.Item1, key.Item2));
        var values = new List<string>(fields.Length + 1) { ((short)command).ToString(CultureInfo.InvariantCulture) };

        foreach (var field in fields)
        {
            Append(values, field.GetValue(payload));
        }

        // 1102 arg is a union (Wiegand and magnetic stripe share the same bytes): only the Wiegand fields are written, as
        // in HID's examples ("1102 0 1234 4 01 0 1 0 26 13 0 13 13 8 1 16 9 0 0").
        if (payload is CC_SCP_CFMT cardFormat)
        {
            Append(values, cardFormat.arg.sensor);
        }

        // 1853 lists only the requested structure IDs, not the whole 32-entry array.
        if (payload is CC_STRSRQ request && request.nStructId is { } ids)
        {
            Append(values, ids[..Math.Clamp((int)request.nListLength, 0, ids.Length)]);
        }

        return string.Join(' ', values);
    }

    /// <summary>Numbers as they are; arrays element by element; small structures (e.g. 1105's free-form fields) field by field.</summary>
    private static void Append(List<string> values, object? value)
    {
        switch (value)
        {
            case Array array:
                foreach (var element in array)
                {
                    Append(values, element);
                }

                break;
            case not null when value.GetType() is { IsValueType: true, IsPrimitive: false, IsEnum: false } structure:
                foreach (var field in structure.GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(field => field.MetadataToken))
                {
                    Append(values, field.GetValue(value));
                }

                break;
            default:
                values.Add(Number(value));
                break;
        }
    }

    private static FieldInfo[] TextFields(Type structureType, AeroCommand command)
    {
        if (!LastTextField.TryGetValue(command, out var lastField))
        {
            throw new InvalidOperationException($"No HID string form is defined for {command.Describe()}.");
        }

        // Metadata order is the declaration order, which is the order of the SDK structure.
        var fields = structureType.GetFields(BindingFlags.Public | BindingFlags.Instance)
            .OrderBy(field => field.MetadataToken)
            .ToArray();
        var lastIndex = Array.FindIndex(fields, field => field.Name == lastField);
        if (lastIndex < 0)
        {
            throw new InvalidOperationException(
                $"{structureType.Name} has no field '{lastField}' — the HID wrapper changed; review {nameof(AeroCommandText)}.");
        }

        return fields[..(lastIndex + 1)];
    }

    private static string Number(object? value) => value switch
    {
        short or int or long or byte or sbyte or ushort or uint => Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        _ => throw new InvalidOperationException($"Field value of type {value?.GetType().Name ?? "null"} has no HID string form."),
    };
}
