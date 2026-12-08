using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Kwy.UI.WPF.Controls.NumberInput;

/*
 <TextBlock
    Text="{Binding TotalCount}"
    local:NumberFormatHelper.Mode="Culture" />

 <TextBox
    Text="{Binding TotalCount}"
    local:NumberFormatHelper.Mode="Culture" />

<TextBlock
    Text="{Binding TotalCount}"
    local:NumberFormatHelper.Mode="Space" />

 <TextBox
    Text="{Binding TotalCount, UpdateSourceTrigger=PropertyChanged}"
    local:NumberFormatHelper.Mode="Space" />

 */

public static class NumberFormatHelper
{
    public static NumberFormatMode GetMode(DependencyObject obj)
        => (NumberFormatMode)obj.GetValue(ModeProperty);

    public static void SetMode(DependencyObject obj, NumberFormatMode value)
        => obj.SetValue(ModeProperty, value);

    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.RegisterAttached(
            "Mode",
            typeof(NumberFormatMode),
            typeof(NumberFormatHelper),
            new PropertyMetadata(NumberFormatMode.None, OnModeChanged));

    #region 数据结构定义

    public enum NumberFormatMode
    {
        None,
        Culture = 2,   // 1,000,000
        Space = 3      // 1 000 000
    }

    public interface INumberFormatService
    {
        /// <summary>
        /// 原始数字字符串转为格式化显示，"1000" → "1,000"、"1000" → "1 000"
        /// </summary>
        /// <param name="raw"></param>
        /// <returns></returns>
        string Format(string raw);

        /// <summary>
        /// 格式化字符串转回原始数字，"1,000" → "1000"、"1 000" → "1000"
        /// </summary>
        /// <param name="formatted"></param>
        /// <returns></returns>
        string RemoveFormat(string formatted);
    }

    public sealed class CultureNumberFormatService : INumberFormatService
    {
        private readonly CultureInfo culture;
        private readonly int decimalDigits;

        public CultureNumberFormatService(
            CultureInfo? culture = null,
            int decimalDigits = 0)
        {
            this.culture = culture ?? CultureInfo.CurrentCulture;
            this.decimalDigits = decimalDigits;
        }

        public string Format(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return raw;

            // 去掉已有分隔符（防止重复格式化）
            raw = RemoveFormat(raw);

            if (!decimal.TryParse(raw, NumberStyles.Any, culture, out var value))
                return raw;

            var format = decimalDigits > 0
                ? "N" + decimalDigits
                : "N0";

            return value.ToString(format, culture);
        }

        public string RemoveFormat(string formatted)
        {
            if (string.IsNullOrWhiteSpace(formatted))
                return formatted;

            var groupSeparator = culture.NumberFormat.NumberGroupSeparator;
            return formatted.Replace(groupSeparator, "");
        }
    }

    private sealed class SpaceNumberFormatService : INumberFormatService
    {
        public string Format(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return raw;

            string value = RemoveFormat(raw);
            int start = value[0] is '+' or '-' ? 1 : 0;
            int end = start;
            while (end < value.Length && char.IsAsciiDigit(value[end]))
                end++;

            if (end - start <= 3)
                return raw;

            var formatted = new StringBuilder(value.Length);
            formatted.Append(value.AsSpan(0, start));
            for (int i = start; i < end; i++)
            {
                if (i > start && (end - i) % 3 == 0)
                    formatted.Append(' ');

                formatted.Append(value[i]);
            }

            formatted.Append(value.AsSpan(end));
            return formatted.ToString();
        }

        public string RemoveFormat(string formatted)
            => formatted?.Replace(" ", "") ?? string.Empty;
    }

    #endregion 数据结构定义

    private static void OnModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element || GetContentProperty(element) is not { } property)
            return;

        var previousMode = (NumberFormatMode)e.OldValue;
        var mode = (NumberFormatMode)e.NewValue;

        if (mode == NumberFormatMode.None)
            element.Loaded -= OnElementLoaded;
        else if (previousMode == NumberFormatMode.None && !element.IsLoaded)
            element.Loaded += OnElementLoaded;

        ApplyFormat(element, property, mode, previousMode);
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        element.Loaded -= OnElementLoaded;

        if (GetContentProperty(element) is { } property)
            ApplyFormat(element, property, GetMode(element), NumberFormatMode.None);
    }

    private static DependencyProperty? GetContentProperty(FrameworkElement element)
        => element switch
        {
            TextBlock => TextBlock.TextProperty,
            TextBox => TextBox.TextProperty,
            Button => ContentControl.ContentProperty,
            _ => null
        };

    private static readonly SpaceNumberFormatService SpaceService = new();

    private static INumberFormatService? CreateService(NumberFormatMode mode)
        => mode switch
        {
            NumberFormatMode.None => null,
            NumberFormatMode.Culture => new CultureNumberFormatService(),
            NumberFormatMode.Space => SpaceService,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
        };

    private static void ApplyFormat(
        FrameworkElement element, DependencyProperty property,
        NumberFormatMode mode, NumberFormatMode previousMode)
    {
        var binding = BindingOperations.GetBinding(element, property);
        var converter = binding?.Converter as NumberDisplayConverter;
        if (converter is not null && converter.Mode == mode)
            return;

        var service = CreateService(mode);
        if (element is TextBox box)
            ApplyTextBoxFormat(box, property, mode, previousMode, binding, converter, service);
        else
            ApplyDisplayFormat(element, property, mode, previousMode, binding, converter, service);
    }

    private static readonly DependencyProperty TextBoxFormatterProperty =
        DependencyProperty.RegisterAttached(
            "TextBoxFormatter", typeof(NumericTextBoxFormatter), typeof(NumberFormatHelper));

    private static void ApplyTextBoxFormat(
        TextBox box, DependencyProperty property, NumberFormatMode mode,
        NumberFormatMode previousMode, Binding? binding,
        NumberDisplayConverter? converter, INumberFormatService? service)
    {
        var formatter = (NumericTextBoxFormatter?)box.GetValue(TextBoxFormatterProperty);
        if (service is null)
        {
            if (formatter is not null)
            {
                formatter.Detach(box);
                box.ClearValue(TextBoxFormatterProperty);
                formatter = null;
            }
        }
        else if (formatter is null)
        {
            formatter = new NumericTextBoxFormatter(box);
            box.SetValue(TextBoxFormatterProperty, formatter);
        }

        if (formatter is not null)
            formatter.FormatService = null;

        try
        {
            ApplyDisplayFormat(box, property, mode, previousMode, binding, converter, service);
        }
        finally
        {
            if (formatter is not null)
                formatter.FormatService = service;
        }
    }

    private static void ApplyDisplayFormat(
        FrameworkElement element, DependencyProperty property, NumberFormatMode mode,
        NumberFormatMode previousMode, Binding? binding,
        NumberDisplayConverter? converter, INumberFormatService? service)
    {
        if (converter is not null)
        {
            if (service is null)
            {
                BindingOperations.SetBinding(element, property, converter.OriginalBinding);
            }
            else
            {
                converter.Mode = mode;
                converter.FormatService = service;
                BindingOperations.GetBindingExpression(element, property)?.UpdateTarget();
            }
        }
        else if (binding is not null && service is not null)
        {
            var formattedBinding = new Binding
            {
                Path = binding.Path,
                Mode = binding.Mode,
                UpdateSourceTrigger = binding.UpdateSourceTrigger,
                StringFormat = binding.StringFormat,
                FallbackValue = binding.FallbackValue,
                TargetNullValue = binding.TargetNullValue,
                Converter = new NumberDisplayConverter
                {
                    Mode = mode,
                    OriginalBinding = binding,
                    FormatService = service
                }
            };

            if (binding.Source != null)
                formattedBinding.Source = binding.Source;
            else if (!string.IsNullOrEmpty(binding.ElementName))
                formattedBinding.ElementName = binding.ElementName;
            else if (binding.RelativeSource != null)
                formattedBinding.RelativeSource = binding.RelativeSource;

            BindingOperations.SetBinding(element, property, formattedBinding);
        }
        else if (!BindingOperations.IsDataBound(element, property) &&
                 element.GetValue(property) is string text)
        {
            var raw = CreateService(previousMode)?.RemoveFormat(text) ?? text;
            var formatted = service?.Format(raw) ?? raw;
            if (formatted != text)
                element.SetCurrentValue(property, formatted);
        }
    }
}
