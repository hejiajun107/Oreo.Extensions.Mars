using System;
using Oreo.Extensions;

namespace Oreo.Extensions.Mars.UI.Config;

/// <summary>
/// 基于 SDK <see cref="OreoFeatureConfigEpoch"/> 的 Mars 侧解析配置缓存：
/// 把纯加载器（<see cref="UiSettingsLoader"/>）产出的已验证不可变设置对象与读取时的
/// 功能配置代际绑定。<see cref="Get"/> 仅在代际未变时复用缓存；代际前进后在下次
/// <see cref="Get"/> 时通过 <see cref="MarsFeatureIniSource"/> 重新实时读取并完整校验一次。
/// <para>
/// 代际前进的触发（由 SDK 生成运行时/引擎通知，非 Mars 轮询）：pack 运行时首次初始化、
/// 重新初始化、新场景/地图/规则 epoch（<see cref="OreoFeatureConfigChangeKind.ScenarioChanged"/>）、
/// 快照恢复/接管（<see cref="OreoFeatureConfigChangeKind.ScenarioRestored"/>）、关闭，以及
/// <see cref="OreoFeatureConfigEpoch.Invalidate"/> 显式失效。恢复通知也保守地触发一次重读，
/// 因为重读始终对当前已加载 rules 进行且代价有界；不声称规则热重载。
/// </para>
/// <para>
/// 失败不缓存、不留半初始化状态：加载器抛出的 <see cref="MarsConfigException"/>（非法值、
/// 跨键约束失败）或宿主读取失败原样传播；本次调用不更新缓存，下一次 <see cref="Get"/>
/// 会重试。新代际的加载失败也不会回退到上一代的旧设置。
/// </para>
/// <para>
/// 线程安全：每个实例用独立锁串行化加载；同一代际的并发调用共享一次加载结果。
/// 在加载前捕获代际快照，因此加载期间发生的代际前进会让结果在下一次调用时立即重读。
/// 加载器不得对同一缓存实例重入调用 <see cref="Get"/>。该缓存只保存托管解析结果，
/// 不进入模拟状态、存档、哈希或网络。
/// </para>
/// </summary>
/// <typeparam name="T">加载器产出的已验证解析结果类型（通常为不可变设置对象）。</typeparam>
public sealed class MarsFeatureConfigCache<T>
{
    private readonly object _gate = new();
    private readonly Func<IMarsIniSource, T> _loader;
    private bool _hasValue;
    private OreoFeatureConfigSnapshot _snapshot;
    private T? _value;

    /// <summary>创建空缓存；<paramref name="loader"/> 通常为 <see cref="UiSettingsLoader"/> 的一个 Load 方法。</summary>
    /// <exception cref="ArgumentNullException"><paramref name="loader"/> 为 null。</exception>
    public MarsFeatureConfigCache(Func<IMarsIniSource, T> loader)
    {
        ArgumentNullException.ThrowIfNull(loader);
        _loader = loader;
    }

    /// <summary>
    /// 返回当前代际的解析结果：代际与缓存项一致时直接复用（不触发任何 INI 读取）；
    /// 否则捕获当前 <see cref="OreoFeatureConfigEpoch.Current"/> 快照后调用加载器一次。
    /// 加载器抛出异常时异常原样传播且不缓存任何值/快照。
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> 为 null。</exception>
    /// <exception cref="MarsConfigException">加载器因非法配置或宿主读取失败而拒绝。</exception>
    public T Get(MarsFeatureIniSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (_gate)
        {
            OreoFeatureConfigSnapshot snapshot = OreoFeatureConfigEpoch.Current;
            if (_hasValue && _snapshot.Generation == snapshot.Generation)
                return _value!;

            // 代际已变：先丢弃上一代结果再加载。失败（MarsConfigException 等）直接向上传播，
            // 缓存保持为空（IsCurrent=false、Snapshot=default），下一次 Get 重试，
            // 绝不把旧代际的设置当作新代际的回退值返回。
            _hasValue = false;
            _value = default;
            _snapshot = default;
            T loaded = _loader(source);
            _value = loaded;
            _snapshot = snapshot;
            _hasValue = true;
            return loaded;
        }
    }

    /// <summary>丢弃缓存结果，使下一次 <see cref="Get"/> 无论代际都重新加载。</summary>
    public void Invalidate()
    {
        lock (_gate)
        {
            _hasValue = false;
            _value = default;
            _snapshot = default;
        }
    }

    /// <summary>是否有缓存结果且其捕获的代际仍等于当前 <see cref="OreoFeatureConfigEpoch.Generation"/>。</summary>
    public bool IsCurrent
    {
        get
        {
            lock (_gate)
                return _hasValue && _snapshot.IsCurrent;
        }
    }

    /// <summary>缓存结果加载前捕获的快照；尚无缓存时为 default。</summary>
    public OreoFeatureConfigSnapshot Snapshot
    {
        get
        {
            lock (_gate)
                return _snapshot;
        }
    }
}
