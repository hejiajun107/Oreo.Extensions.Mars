using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Oreo.Extensions.Mars.UI.Config;

/// <summary>
/// 功能级最终配置的只读键值来源。实现必须区分“键不存在”与“键存在但值为空”：
/// 返回 true 时 rawValue 可为空串；返回 false 时按缺键取默认。正式宿主适配器
/// 应由 Oreo 扩展层功能级 INI 通道（或官方实现）支撑；纯文档实现只用于不依赖 SDK 的检查/工具。
/// 节名与键名的大小写约定由实现负责（本仓库文档实现为 ASCII 不区分大小写）。
/// </summary>
public interface IMarsIniSource
{
    bool TryGetValue(string section, string key, out string? rawValue);
}

public sealed class MarsIniParseException : FormatException
{
    public MarsIniParseException(int lineNumber, string message)
        : base($"Mars INI parse error at line {lineNumber}: {message}")
    {
        LineNumber = lineNumber;
    }

    public int LineNumber { get; }
}

/// <summary>
/// 仓库模板/工具用的纯文本 INI 读取器：节名与键名 ASCII 不区分大小写；整行 ; 或 # 注释；
/// 键值首个 '=' 后全部为值并去首尾空白；重复键后写覆盖前写；未知节/键仅存储不解释。
/// 它不是引擎最终合并 INI 的替代品，运行时正式来源必须走扩展层公开通道。
/// </summary>
public sealed class MarsIniDocument : IMarsIniSource
{
    private readonly Dictionary<string, Dictionary<string, string>> _sections =
        new(StringComparer.OrdinalIgnoreCase);

    private MarsIniDocument() { }

    public static MarsIniDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var doc = new MarsIniDocument();
        Dictionary<string, string>? current = null;
        using var reader = new StringReader(text);
        int lineNumber = 0;
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            lineNumber++;
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] == ';' || trimmed[0] == '#')
            {
                continue;
            }
            if (trimmed[0] == '[')
            {
                if (trimmed[trimmed.Length - 1] != ']')
                {
                    throw new MarsIniParseException(lineNumber, "unterminated section header");
                }
                string sectionName = trimmed[1..^1].Trim();
                if (sectionName.Length == 0)
                {
                    throw new MarsIniParseException(lineNumber, "empty section name");
                }
                if (!doc._sections.TryGetValue(sectionName, out current))
                {
                    current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    doc._sections[sectionName] = current;
                }
                continue;
            }
            int equals = trimmed.IndexOf('=');
            if (equals <= 0)
            {
                throw new MarsIniParseException(lineNumber, "expected 'key=value' or '[section]'");
            }
            if (current is null)
            {
                throw new MarsIniParseException(lineNumber, "key outside any section");
            }
            string key = trimmed[..equals].Trim();
            if (key.Length == 0)
            {
                throw new MarsIniParseException(lineNumber, "empty key name");
            }
            current[key] = trimmed[(equals + 1)..].Trim();
        }
        return doc;
    }

    public bool TryGetValue(string section, string key, out string? rawValue)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(key);
        if (_sections.TryGetValue(section, out var values) && values.TryGetValue(key, out string? found))
        {
            rawValue = found;
            return true;
        }
        rawValue = null;
        return false;
    }
}

/// <summary>严格配置失败：包含节/键/原值/原因，供调用方记录一次并禁用对应功能，不静默截断或部分回退。</summary>
public sealed class MarsConfigException : FormatException
{
    public MarsConfigException(string section, string key, string? rawValue, string reason)
        : base($"Mars INI [{section}] {key}: {reason} (raw value: {(rawValue is null ? "<absent>" : "'" + rawValue + "'")})")
    {
        Section = section;
        Key = key;
        RawValue = rawValue;
        Reason = reason;
    }

    public string Section { get; }
    public string Key { get; }
    public string? RawValue { get; }
    public string Reason { get; }
}

internal static class MarsIniScalars
{
    internal static bool Boolean(IMarsIniSource source, string section, string key, bool defaultValue)
    {
        if (!source.TryGetValue(section, key, out string? raw) || string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }
        string value = raw.Trim();
        if (value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (value == "0" || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "no", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        throw new MarsConfigException(section, key, raw, "expected a boolean: true/false, yes/no, or 1/0 (ASCII case-insensitive)");
    }

    internal static int Int32(IMarsIniSource source, string section, string key, int defaultValue, int min, int max)
    {
        if (!source.TryGetValue(section, key, out string? raw) || string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }
        string value = raw.Trim();
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            throw new MarsConfigException(section, key, raw, $"expected a decimal Int32 (invariant culture) in [{min}, {max}]");
        }
        if (parsed < min || parsed > max)
        {
            throw new MarsConfigException(section, key, raw, $"value {parsed.ToString(CultureInfo.InvariantCulture)} is outside the allowed range [{min}, {max}]");
        }
        return parsed;
    }

    /// <summary>缺键返回默认；存在但为空串/空白返回空串（保留“显式空”语义），否则返回去空白后的原始字符串。</summary>
    internal static string String(IMarsIniSource source, string section, string key, string defaultValue)
    {
        if (!source.TryGetValue(section, key, out string? raw) || raw is null)
        {
            return defaultValue;
        }
        return raw.Trim();
    }

    internal static string EnumToken(IMarsIniSource source, string section, string key, string defaultValue, params string[] accepted)
    {
        if (!source.TryGetValue(section, key, out string? raw) || string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }
        string value = raw.Trim();
        foreach (string candidate in accepted)
        {
            if (string.Equals(value, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }
        throw new MarsConfigException(section, key, raw, "expected one of: " + string.Join(", ", accepted));
    }

    internal static byte[] Channels(IMarsIniSource source, string section, string key, byte[] defaultValue, int count)
    {
        if (!source.TryGetValue(section, key, out string? raw) || string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }
        string[] parts = raw.Split(',');
        if (parts.Length != count)
        {
            throw new MarsConfigException(section, key, raw, $"expected exactly {count} comma-separated decimal channels 0..255");
        }
        var result = new byte[count];
        for (int i = 0; i < count; i++)
        {
            string part = parts[i].Trim();
            if (!byte.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out result[i]))
            {
                throw new MarsConfigException(section, key, raw, $"channel {i + 1} must be a decimal byte 0..255");
            }
        }
        return result;
    }
}
