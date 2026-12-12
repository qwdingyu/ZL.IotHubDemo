using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ZL.IotEngine.Diagnostics;

namespace ZL.IotHub.Sample.GettingStarted.Scenarios;

/// <summary>
/// 场景十：进场前自检 —— 离线校验 + 活体探测（默认只读）。
///
/// <para>
/// 集成商到现场最怕"连上了才发现地址/类型不对"。<c>IotProbe</c> 把两件事串起来：
/// ① 离线校验点表/协议/地址（不连设备）；② 连接后逐点读取、格式化并给出报告。
/// 默认**只读**；写读回必须显式 <c>AllowWrite=true</c> + TagId 白名单。
/// </para>
/// 本场景用临时 XML + VirtualPlc，零外部依赖；真实设备只需换配置文件。
/// </summary>
public sealed class ProbeScenario : IScenario
{
    public string Title => "10 进场前自检";

    public string Description => "IotProbe 先离线校验点表，再连接逐点读取；默认只读，输出可取证报告。零外部依赖。";

    public ScenarioCategory Category => ScenarioCategory.Operations;

    public bool RequiresRealDevice => false;

    public bool RequiresSimulator => false;

    public async Task RunAsync(Action<string> log, CancellationToken ct)
    {
        var path = Path.Combine(Path.GetTempPath(), "zl-probe-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            // Port 即使对 virtual 也必须合法：离线校验按真实设备契约检查 1~65535。
            File.WriteAllText(path,
                "<Device DeviceId=\"PROBE-DEMO\" Protocol=\"virtual\" Port=\"65500\" ReadInterval=\"100\">" +
                "<TagItem Id=\"COUNT\" Address=\"D0\" DataTypeCode=\"short\" TagType=\"M\" AccessMode=\"ReadWrite\" />" +
                "<TagItem Id=\"TEMP\" Address=\"D2\" DataTypeCode=\"float\" TagType=\"M\" AccessMode=\"ReadOnly\" />" +
                "</Device>");

            log("[1] 离线校验（不连 PLC）");
            var report = await IotProbe.RunAsync(path, new ProbeOptions
            {
                IncludeOffline = true,
                IncludeLive = true,
                AllowWrite = false,          // 安全默认：绝不写现场
            }).ConfigureAwait(false);

            log($"   离线通过={report.Offline?.IsSuccess}  已连接={report.Connected}  点位={report.Tags.Count}");
            if (report.Offline?.Errors?.Count > 0)
                foreach (var e in report.Offline.Errors) log("   · " + e);

            log(string.Empty);
            log("[2] 活体探测（逐点读取 + 格式化）");
            foreach (var t in report.Tags)
            {
                log($"  {(t.ReadOk && t.FormatOk ? "✅" : "❌")} {t.TagId,-8} 值={t.Value,-8} 字节={t.Length,-3} 耗时={t.ElapsedMs}ms {t.Message}");
            }

            log(string.Empty);
            if (report.IsSuccess)
            {
                log($"✅ 进场前自检通过：离线校验 + 活体探测 {report.Tags.Count}/{report.Tags.Count}（全程未写设备）");
            }
            else
            {
                // 失败行自带关键计数：只看汇总日志也能判断是"离线 / 未连接 / 哪个点位"，
                // 不必回头翻上文（CI 与现场截图往往只留最后几行）。
                int okTags = report.Tags.Count(t => t.ReadOk && t.FormatOk);
                log($"❌ 进场前自检失败：离线通过={report.Offline?.IsSuccess}  已连接={report.Connected}"
                    + $"  点位通过={okTags}/{report.Tags.Count}");
                if (!string.IsNullOrEmpty(report.Error)) log("   原因：" + report.Error);
                foreach (var e in report.Warnings) log("   · " + e);
            }
        }
        catch (Exception ex)
        {
            log("❌ 进场前自检异常：" + ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            try { File.Delete(path); } catch { /* 临时文件清理失败不影响结果 */ }
        }
    }
}
