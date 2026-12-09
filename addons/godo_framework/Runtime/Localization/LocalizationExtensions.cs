using System;
using System.Globalization;

#nullable enable

namespace GoDo;

/// <summary>按当前玩家语言格式化动态文本。</summary>
public static class LocalizationExtensions
{
    /// <summary>用本地化服务的当前 Locale 格式化 .NET 组合模板。</summary>
    /// <param name="localization">提供当前玩家 Locale 的本地化服务。</param>
    /// <param name="template">包含 <c>{0}</c> 等位置占位符的模板，通常来自一次普通或复数翻译。</param>
    /// <param name="args">占位符引用的参数，单个参数可为 <see langword="null"/>。</param>
    /// <returns>按玩家 Locale 处理数字、日期及其他可格式化参数后的文本。</returns>
    /// <remarks>当前平台的 .NET 无法识别该 Locale 时使用固定区域性。线程的区域性和 UI 区域性保持原值。</remarks>
    /// <exception cref="ArgumentNullException">服务、模板或参数数组为 <see langword="null"/>。</exception>
    /// <exception cref="FormatException">模板语法、参数索引或参数格式无效。</exception>
    /// <exception cref="InvalidOperationException">当前不在 Godot 主线程，或 GoDoRuntime 尚未初始化。</exception>
    public static string Format(this ILocalizationService localization, string template, params object?[] args)
    {
        MainThreadGuard.VerifyAccess();
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(args);

        CultureInfo culture;
        try
        {
            culture = CultureInfo.GetCultureInfo(localization.CurrentLocale.Replace('_', '-'));
        }
        catch (CultureNotFoundException)
        {
            culture = CultureInfo.InvariantCulture;
        }

        return string.Format(culture, template, args);
    }
}
