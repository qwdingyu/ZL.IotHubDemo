namespace ZL.IotHub.Sample.GettingStarted;

/// <summary>
/// 一个可运行场景。左侧每个按钮对应一个实现类。
///
/// <para>
/// ── 为什么场景与 UI 解耦 ────────────────────────────────────────────────
/// 同一份 <see cref="RunAsync"/> 既被 WinForm 按钮调用，也被 <c>--headless</c>
/// 的命令行入口调用 ⇒ CI 验的就是客户点按钮跑的那段代码，
/// 不会出现"演示能跑、自动化跑的是另一套"。
/// </para>
/// <para>
/// ⚠️ 实现约定：
/// <list type="bullet">
///   <item>**不得**直接 <c>Console.WriteLine</c>——统一走 <c>log</c> 回调，
///         才能同时落到 WinForm 文本框与控制台；</item>
///   <item>**不得**吞异常：抛出去由宿主统一展示（否则客户只看到"没输出"）；</item>
///   <item>耗时操作要响应 <paramref name="ct"/>，否则"取消"按钮无效。</item>
/// </list>
/// </para>
/// </summary>
public interface IScenario
{
    /// <summary>按钮上显示的名字（简短，客户一眼知道是什么）。</summary>
    string Title { get; }

    /// <summary>一句话说明：这个场景回答什么问题。</summary>
    string Description { get; }

    /// <summary>
    /// 是否需要真 PLC / 外部仿真器。
    /// <para><c>false</c> ⇒ 走进程内 VirtualPlc，开箱即跑（入门场景应当全部是 false）。</para>
    /// </summary>
    bool RequiresRealDevice { get; }

    /// <summary>执行场景。</summary>
    /// <param name="log">输出回调（实现不得自己 Console.WriteLine）。</param>
    /// <param name="ct">取消令牌。</param>
    Task RunAsync(Action<string> log, CancellationToken ct);
}
