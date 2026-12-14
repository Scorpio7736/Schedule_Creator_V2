using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Schedule_Creator_V2;

public sealed class EmailSectionTransition : Decorator
{
    public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.Register(
        nameof(IsExpanded), typeof(bool), typeof(EmailSectionTransition),
        new PropertyMetadata(true, OnIsExpandedChanged));

    private static readonly DependencyProperty ExpansionProperty = DependencyProperty.Register(
        "Expansion", typeof(double), typeof(EmailSectionTransition),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is null)
        {
            return default;
        }

        // Keep the editor at its natural height and reveal it through the clipped viewport.
        Child.Measure(new Size(constraint.Width, double.PositiveInfinity));
        var size = Child.DesiredSize;
        return new Size(size.Width, size.Height * (double)GetValue(ExpansionProperty));
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Child?.Arrange(new Rect(0, 0, arrangeSize.Width, Child.DesiredSize.Height));
        return arrangeSize;
    }

    private static void OnIsExpandedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var section = (EmailSectionTransition)sender;
        double target = (bool)e.NewValue ? 1 : 0;
        double current = (double)section.GetValue(ExpansionProperty);

        section.BeginAnimation(ExpansionProperty, null);
        section.SetValue(ExpansionProperty, target);
        if (section.IsLoaded && SystemParameters.ClientAreaAnimation && current != target)
        {
            section.BeginAnimation(ExpansionProperty, new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(180))
            {
                DecelerationRatio = 0.65,
                FillBehavior = FillBehavior.Stop
            });
        }
    }
}
