namespace EdsDcfNet.Extensions;

using System.Globalization;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

/// <summary>
/// Extension methods for ObjectDictionary to make it easier to work with CANopen objects.
/// </summary>
public static class ObjectDictionaryExtensions
{
    /// <summary>
    /// Gets an object by index, or null if not found.
    /// </summary>
    public static CanOpenObject? GetObject(this ObjectDictionary objDict, ushort index)
    {
        return objDict.Objects.TryGetValue(index, out var obj) ? obj : null;
    }

    /// <summary>
    /// Gets a sub-object by index and sub-index, or null if not found.
    /// </summary>
    public static CanOpenSubObject? GetSubObject(this ObjectDictionary objDict, ushort index, byte subIndex)
    {
        var obj = objDict.GetObject(index);
        return obj?.SubObjects.TryGetValue(subIndex, out var subObj) == true ? subObj : null;
    }

    /// <summary>
    /// Sets the parameter value for an object.
    /// </summary>
    /// <returns><c>true</c> if the object was found and the value was set; <c>false</c> if the object does not exist.</returns>
    public static bool SetParameterValue(this ObjectDictionary objDict, ushort index, string value)
    {
        if (objDict.Objects.TryGetValue(index, out var obj))
        {
            if (obj.FdAccess != null)
                CheckFdText(value, obj.DataType);
            obj.ParameterValue = value;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Sets the parameter value for a sub-object.
    /// </summary>
    /// <returns><c>true</c> if the sub-object was found and the value was set; <c>false</c> if the object or sub-object does not exist.</returns>
    public static bool SetParameterValue(this ObjectDictionary objDict, ushort index, byte subIndex, string value)
    {
        if (IsFdScalar(objDict, index, subIndex))
            return objDict.SetParameterValue(index, value);
        var subObj = objDict.GetSubObject(index, subIndex);
        if (subObj != null)
        {
            if (subObj.FdAccess != null)
                CheckFdText(value, subObj.DataType);
            subObj.ParameterValue = value;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Gets the parameter value for an object (returns configured value if available, otherwise default value).
    /// </summary>
    public static string? GetParameterValue(this ObjectDictionary objDict, ushort index)
    {
        var obj = objDict.GetObject(index);
        return obj?.FdAccess != null ? FdValue.Resolve(obj.ParameterValue, obj.DefaultValue, obj.DataType)
            : obj?.ParameterValue ?? obj?.DefaultValue;
    }

    /// <summary>
    /// Gets the parameter value for a sub-object (returns configured value if available, otherwise default value).
    /// </summary>
    public static string? GetParameterValue(this ObjectDictionary objDict, ushort index, byte subIndex)
    {
        if (IsFdScalar(objDict, index, subIndex))
            return objDict.GetParameterValue(index);
        var subObj = objDict.GetSubObject(index, subIndex);
        return subObj?.FdAccess != null ? FdValue.Resolve(subObj.ParameterValue, subObj.DefaultValue, subObj.DataType)
            : subObj?.ParameterValue ?? subObj?.DefaultValue;
    }

    /// <summary>
    /// Gets an object's configured or default value converted to the .NET type indicated
    /// by its CANopen data type.
    /// </summary>
    /// <param name="objDict">The object dictionary.</param>
    /// <param name="index">Object index.</param>
    /// <param name="subIndex">
    /// Optional sub-object sub-index. Omit (or pass <see langword="null"/>) for the
    /// object-level value. The second positional argument is always the sub-index;
    /// pass <paramref name="nodeId"/> by name for object-level reads.
    /// </param>
    /// <param name="nodeId">
    /// Optional node ID used to evaluate <c>$NODEID</c> formulas in the configured or default value.
    /// </param>
    /// <returns>The typed value, or <see langword="null"/> if the object/sub-object or value does not exist.</returns>
    public static object? GetParameterValueAsObject(this ObjectDictionary objDict, ushort index, byte? subIndex = null, byte? nodeId = null)
    {
        if (subIndex.HasValue && !IsFdScalar(objDict, index, subIndex.Value))
        {
            return GetSubObjectParameterValueAsObject(objDict, index, subIndex.Value, nodeId);
        }

        var obj = objDict.GetObject(index);
        var value = obj?.FdAccess != null
            ? FdValue.Resolve(obj.ParameterValue, obj.DefaultValue, obj.DataType)
            : ResolveParameterOrDefaultValue(obj?.ParameterValue, obj?.DefaultValue, obj?.DataType);
        if (value is null)
        {
            return null;
        }

        // Explicit DataType=0 from EDS parsing is HasValue but not a real CANopen type
        // (same sentinel sub-objects use when the field is omitted).
        if (obj!.DataType is null or 0)
        {
            throw new InvalidOperationException("Object 0x" + index.ToString("X4", CultureInfo.InvariantCulture) + " does not define a CANopen data type.");
        }

        return obj.FdAccess != null ? FdValue.Parse(value, obj.DataType.Value, nodeId) : CanOpenValueConverter.Parse(value, obj.DataType.Value, nodeId);
    }

    // Retain raw numeric text and formulas. Textual FD payloads and file
    // references have the same representability rules in both overloads.
    private static void CheckFdText(string value, ushort? type)
    {
        if (value != null && (type == CanOpenDataType.VisibleString ||
            type is CanOpenDataType.OctetString or CanOpenDataType.Domain && value.StartsWith("file:", StringComparison.OrdinalIgnoreCase)))
            FdValue.Format(value, type.Value);
    }

    private static bool IsFdScalar(ObjectDictionary dictionary, ushort index, byte subIndex)
        => subIndex == 0 && dictionary.GetObject(index) is
            { ObjectType: CanOpenObjectType.Var or CanOpenObjectType.Domain or CanOpenObjectType.DefType, FdAccess: not null };

    private static object? GetSubObjectParameterValueAsObject(ObjectDictionary objDict, ushort index, byte subIndex, byte? nodeId)
    {
        var subObj = objDict.GetSubObject(index, subIndex);
        var value = subObj?.FdAccess != null
            ? FdValue.Resolve(subObj.ParameterValue, subObj.DefaultValue, subObj.DataType)
            : ResolveParameterOrDefaultValue(subObj?.ParameterValue, subObj?.DefaultValue, subObj?.DataType);
        if (value is null)
        {
            return null;
        }

        // Sub-objects store a missing DataType as 0 (see ParseSubObject default), unlike
        // top-level objects which leave DataType null when the field is omitted.
        // ApplyDomainDataTypeDefault is the exception: a DOMAIN sub-index then exposes 0x000F.
        if (subObj!.DataType == 0)
        {
            throw new InvalidOperationException(
                "Sub-object 0x" + index.ToString("X4", CultureInfo.InvariantCulture) + ":" + subIndex.ToString("X2", CultureInfo.InvariantCulture) + " does not define a CANopen data type.");
        }

        return subObj.FdAccess != null ? FdValue.Parse(value, subObj.DataType, nodeId) : CanOpenValueConverter.Parse(value, subObj.DataType, nodeId);
    }

    /// <summary>
    /// Gets an object's or sub-object's configured or default value as <typeparamref name="T"/>.
    /// </summary>
    /// <param name="objDict">The object dictionary.</param>
    /// <param name="index">Object index.</param>
    /// <param name="subIndex">
    /// Optional sub-object sub-index. Omit (or pass <see langword="null"/>) for the
    /// object-level value. The second positional argument is always the sub-index;
    /// pass <paramref name="nodeId"/> by name for object-level reads.
    /// </param>
    /// <param name="nodeId">
    /// Optional node ID used to evaluate <c>$NODEID</c> formulas in the configured or default value.
    /// </param>
    /// <remarks>FD UNSIGNED8 values support Boolean reads when the application sets <see cref="CanOpenFdAccess.IsBoolean"/>.</remarks>
    /// <exception cref="FormatException">An FD Boolean is outside the range 0 to 1.</exception>
    /// <exception cref="KeyNotFoundException">The object/sub-object or its configured/default value does not exist.</exception>
    public static T GetParameterValue<T>(this ObjectDictionary objDict, ushort index, byte? subIndex = null, byte? nodeId = null)
    {
        var value = objDict.GetParameterValueAsObject(index, subIndex, nodeId);
        // Annex B Booleans have an UNSIGNED8 wire type. Keep byte reads lossless.
        if (typeof(T) == typeof(bool) && value is byte number)
        {
            var access = subIndex.HasValue && !IsFdScalar(objDict, index, subIndex.Value)
                ? objDict.GetSubObject(index, subIndex.Value)!.FdAccess
                : objDict.GetObject(index)!.FdAccess;
            if (access?.IsBoolean == true)
                value = number switch
                {
                    0 => false,
                    1 => true,
                    _ => throw new FormatException("A CANopen FD Boolean must be 0 or 1.")
                };
        }
        return CastParameterValue<T>(value, index, subIndex);
    }

    /// <summary>
    /// Converts and sets an object's parameter value according to its CANopen data type.
    /// </summary>
    /// <returns><c>true</c> if the object was found and the value was set.</returns>
    public static bool SetParameterValue(this ObjectDictionary objDict, ushort index, object value)
    {
        EnsureNotNull(value, nameof(value));

        var obj = objDict.GetObject(index);
        if (obj == null)
        {
            return false;
        }

        // Explicit DataType=0 from EDS parsing is HasValue but not a real CANopen type
        // (same sentinel sub-objects use when the field is omitted).
        if (obj.DataType is null or 0)
        {
            throw new InvalidOperationException("Object 0x" + index.ToString("X4", CultureInfo.InvariantCulture) + " does not define a CANopen data type.");
        }

        obj.ParameterValue = obj.FdAccess != null ? FdValue.Format(value, obj.DataType.Value, obj.FdAccess.IsBoolean) : CanOpenValueConverter.Format(value, obj.DataType.Value);
        return true;
    }

    /// <summary>
    /// Converts and sets a sub-object's parameter value according to its CANopen data type.
    /// </summary>
    /// <returns><c>true</c> if the sub-object was found and the value was set.</returns>
    public static bool SetParameterValue(this ObjectDictionary objDict, ushort index, byte subIndex, object value)
    {
        EnsureNotNull(value, nameof(value));
        if (IsFdScalar(objDict, index, subIndex))
            return objDict.SetParameterValue(index, value);

        var subObj = objDict.GetSubObject(index, subIndex);
        if (subObj == null)
        {
            return false;
        }

        // Sub-objects store a missing DataType as 0 (see ParseSubObject default), unlike
        // top-level objects which leave DataType null when the field is omitted.
        // ApplyDomainDataTypeDefault is the exception: a DOMAIN sub-index then exposes 0x000F.
        if (subObj.DataType == 0)
        {
            throw new InvalidOperationException(
                "Sub-object 0x" + index.ToString("X4", CultureInfo.InvariantCulture) + ":" + subIndex.ToString("X2", CultureInfo.InvariantCulture) + " does not define a CANopen data type.");
        }

        subObj.ParameterValue = subObj.FdAccess != null ? FdValue.Format(value, subObj.DataType, subObj.FdAccess.IsBoolean) : CanOpenValueConverter.Format(value, subObj.DataType);
        return true;
    }

    /// <summary>
    /// Gets all objects of a specific type (mandatory, optional, or manufacturer).
    /// </summary>
    public static IEnumerable<CanOpenObject> GetObjectsByType(this ObjectDictionary objDict, ObjectCategory category)
    {
        var indices = category switch
        {
            ObjectCategory.Mandatory => objDict.MandatoryObjects,
            ObjectCategory.Optional => objDict.OptionalObjects,
            ObjectCategory.Manufacturer => objDict.ManufacturerObjects,
            _ => Enumerable.Empty<ushort>()
        };

        return indices.Select(idx => objDict.GetObject(idx)).Where(obj => obj != null)!;
    }

    /// <summary>
    /// Gets all PDO communication parameter objects (0x1400-0x15FF for RPDO, 0x1800-0x19FF for TPDO).
    /// </summary>
    public static IEnumerable<CanOpenObject> GetPdoCommunicationParameters(this ObjectDictionary objDict, bool transmit = true)
    {
        var startIndex = (ushort)(transmit ? 0x1800 : 0x1400);
        var endIndex = (ushort)(transmit ? 0x19FF : 0x15FF);

        return objDict.Objects.Values
            .Where(obj => obj.Index >= startIndex && obj.Index <= endIndex)
            .OrderBy(obj => obj.Index);
    }

    /// <summary>
    /// Gets all PDO mapping parameter objects (0x1600-0x17FF for RPDO, 0x1A00-0x1BFF for TPDO).
    /// </summary>
    public static IEnumerable<CanOpenObject> GetPdoMappingParameters(this ObjectDictionary objDict, bool transmit = true)
    {
        var startIndex = (ushort)(transmit ? 0x1A00 : 0x1600);
        var endIndex = (ushort)(transmit ? 0x1BFF : 0x17FF);

        return objDict.Objects.Values
            .Where(obj => obj.Index >= startIndex && obj.Index <= endIndex)
            .OrderBy(obj => obj.Index);
    }

    private static T CastParameterValue<T>(object? value, ushort index, byte? subIndex)
    {
        var address = subIndex.HasValue
            ? "0x" + index.ToString("X4", CultureInfo.InvariantCulture) + ":" + subIndex.Value.ToString("X2", CultureInfo.InvariantCulture)
            : "0x" + index.ToString("X4", CultureInfo.InvariantCulture);
        if (value == null)
        {
            throw new KeyNotFoundException($"Object Dictionary value {address} does not exist.");
        }

        if (value is T typedValue)
        {
            return typedValue;
        }

        throw new InvalidCastException(
            $"Object Dictionary value {address} has .NET type {value.GetType().Name}, not {typeof(T).Name}.");
    }

    private static void EnsureNotNull(object? value, string parameterName)
    {
        if (value == null)
        {
            throw new ArgumentNullException(parameterName);
        }
    }

    /// <summary>
    /// Prefers a non-missing configured value, otherwise a non-missing default value.
    /// Empty/whitespace handling is applied per field so a blank ParameterValue does not
    /// block fallback to a usable DefaultValue.
    /// </summary>
    private static string? ResolveParameterOrDefaultValue(string? parameterValue, string? defaultValue, ushort? dataType)
    {
        if (!IsMissingValue(parameterValue, dataType))
        {
            return parameterValue;
        }

        if (!IsMissingValue(defaultValue, dataType))
        {
            return defaultValue;
        }

        return null;
    }

    /// <summary>
    /// Decides whether a resolved textual value should be treated as "no value".
    /// Parsed models store a missing DefaultValue as an empty string, so empty is always
    /// missing. Whitespace-only is missing too, except for string data types where
    /// whitespace is representable content that the writers persist, and except when
    /// <paramref name="dataType"/> is null or the parser sentinel 0 — then any
    /// non-empty text must stay present so typed APIs can reject the untyped object.
    /// </summary>
    private static bool IsMissingValue(string? value, ushort? dataType)
    {
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        // VISIBLE_STRING / UNICODE_STRING keep whitespace; unknown/sentinel DataType
        // must also keep it so GetParameterValueAsObject can throw rather than return null.
        var preserveWhitespace = dataType is null or 0 or 0x0009 or 0x000B;
        return !preserveWhitespace && string.IsNullOrWhiteSpace(value);
    }
}

/// <summary>
/// Category of CANopen objects.
/// </summary>
public enum ObjectCategory
{
    /// <summary>
    /// Mandatory objects that must be implemented by all CANopen devices.
    /// </summary>
    Mandatory,

    /// <summary>
    /// Optional objects that may be implemented by CANopen devices.
    /// </summary>
    Optional,

    /// <summary>
    /// Manufacturer-specific objects defined by the device manufacturer.
    /// </summary>
    Manufacturer
}
