using System;

namespace Oreo.Extensions.Mars.UI.Core;

/// <summary>单位选择栏格子最终采用的绘制来源。</summary>
public enum CameoDrawSource
{
    /// <summary>art 节 CameoPCX 指定的 PCX。</summary>
    CameoPcx = 0,
    /// <summary>art 节 Cameo 指定的 SHP（名字已补 .shp）。</summary>
    CameoShp = 1,
    /// <summary>引擎类型字段 CameoFile 对应的 SHP（名字已补 .shp）。</summary>
    EngineCameoFileShp = 2,
    /// <summary>Mars MissingCameoAsset 配置的 PCX 占位。</summary>
    MarsPlaceholderPcx = 3,
    /// <summary>引擎类型默认 missing cameo SHP（无文件名，由引擎资源句柄绘制）。</summary>
    EngineDefaultMissingCameo = 4,
    /// <summary>全部来源都不可用时的纯黑填充。</summary>
    BlackFill = 5,
}

/// <summary>cameo 解析所需的只读元数据（由引擎最终 rules/art/类型字段适配层提供；这里不做 INI 读取）。</summary>
public readonly record struct UnitCameoMetadata(
    string TypeId,
    string? RulesImage,
    string? ArtCameoPcx,
    string? ArtCameo,
    string? EngineCameoFile,
    bool EngineDefaultCameoAvailable);

/// <summary>解析结果：来源与该来源要加载的资源名（EngineDefaultMissingCameo/BlackFill 无文件名）。</summary>
public readonly record struct CameoDrawChoice(CameoDrawSource Source, string? AssetFile);

/// <summary>
/// 复刻参考 UnitFilterButton 的纯 cameo 选择优先级：
/// art 节 CameoPCX(PCX) → art Cameo(SHP) → 引擎 CameoFile(SHP) → Mars MissingCameoAsset(PCX)
/// → 引擎默认 missing cameo SHP → 黑底。每级必须先经调用方 canLoad 探测可用，失败才继续下一级。
/// 不访问文件系统/引擎资源、不加载或绘制图像、不缓存；真实适配层负责素材探测/缓存/绘制。
/// </summary>
public static class UnitCameoResolver
{
    /// <summary>
    /// 定位 ART 节：类型 ID 非空时取最终 rules Image=（去空白），缺省/空白回退类型 ID；
    /// 类型 ID 缺失则无 ART 上下文返回空串（跳过 art 的 CameoPCX/Cameo）。
    /// </summary>
    public static string ResolveArtSection(UnitCameoMetadata metadata)
    {
        string id = Clean(metadata.TypeId);
        if (id.Length == 0)
        {
            return string.Empty;
        }
        string image = Clean(metadata.RulesImage);
        return image.Length == 0 ? id : image;
    }

    /// <summary>参考 LoadCameoSHP 命名：无 .shp 后缀（ASCII 不区分大小写）时追加 .shp；已有后缀保留原样。</summary>
    public static string NormalizeShpName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string clean = name.Trim();
        return clean.EndsWith(".shp", StringComparison.OrdinalIgnoreCase) ? clean : clean + ".shp";
    }

    public static CameoDrawChoice Resolve(
        UnitCameoMetadata metadata,
        string? missingCameoAsset,
        Func<CameoDrawSource, string, bool> canLoad)
    {
        ArgumentNullException.ThrowIfNull(canLoad);

        string artSection = ResolveArtSection(metadata);
        if (artSection.Length > 0)
        {
            string pcx = Clean(metadata.ArtCameoPcx);
            if (pcx.Length > 0 && canLoad(CameoDrawSource.CameoPcx, pcx))
            {
                return new CameoDrawChoice(CameoDrawSource.CameoPcx, pcx);
            }
            string cameo = Clean(metadata.ArtCameo);
            if (cameo.Length > 0)
            {
                string file = NormalizeShpName(cameo);
                if (canLoad(CameoDrawSource.CameoShp, file))
                {
                    return new CameoDrawChoice(CameoDrawSource.CameoShp, file);
                }
            }
        }

        string engineFile = Clean(metadata.EngineCameoFile);
        if (engineFile.Length > 0)
        {
            string file = NormalizeShpName(engineFile);
            if (canLoad(CameoDrawSource.EngineCameoFileShp, file))
            {
                return new CameoDrawChoice(CameoDrawSource.EngineCameoFileShp, file);
            }
        }

        string placeholder = Clean(missingCameoAsset);
        if (placeholder.Length > 0 && canLoad(CameoDrawSource.MarsPlaceholderPcx, placeholder))
        {
            return new CameoDrawChoice(CameoDrawSource.MarsPlaceholderPcx, placeholder);
        }

        if (metadata.EngineDefaultCameoAvailable)
        {
            return new CameoDrawChoice(CameoDrawSource.EngineDefaultMissingCameo, null);
        }
        return new CameoDrawChoice(CameoDrawSource.BlackFill, null);
    }

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;
}
