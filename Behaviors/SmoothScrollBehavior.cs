using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace El3Almey.Wpf.Behaviors;

/// <summary>
/// Adds eased mouse-wheel scrolling to ScrollViewer controls without changing
/// their content, virtualization, or normal scrollbar behavior.
/// </summary>
public static class SmoothScrollBehavior
{
    private const double WheelStep = 96d;
    private const double AnimationDurationSeconds = 0.18d;

    private sealed class AnimationState
    {
        public double StartOffset { get; set; }
        public double TargetOffset { get; set; }
        public long StartedAt { get; set; }
        public bool IsAnimating { get; set; }
        public EventHandler? RenderingHandler { get; set; }
    }

    private static readonly ConditionalWeakTable<ScrollViewer, AnimationState> States = new();

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(SmoothScrollBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static void SetIsEnabled(DependencyObject element, bool value) =>
        element.SetValue(IsEnabledProperty, value);

    public static bool GetIsEnabled(DependencyObject element) =>
        (bool)element.GetValue(IsEnabledProperty);

    private static void OnIsEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (dependencyObject is not ScrollViewer scrollViewer)
            return;

        if ((bool)e.NewValue)
            scrollViewer.AddHandler(Mouse.MouseWheelEvent, new MouseWheelEventHandler(OnMouseWheel), true);
        else
            scrollViewer.RemoveHandler(Mouse.MouseWheelEvent, new MouseWheelEventHandler(OnMouseWheel));
    }

    private static void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollViewer scrollViewer || e.Delta == 0 || !scrollViewer.IsEnabled)
            return;

        var state = States.GetValue(scrollViewer, _ => new AnimationState());
        var currentTarget = state.IsAnimating ? state.TargetOffset : scrollViewer.VerticalOffset;
        var requestedTarget = currentTarget - (e.Delta / 120d * WheelStep);
        var target = Math.Clamp(requestedTarget, 0d, scrollViewer.ScrollableHeight);

        // Let the wheel event bubble to a parent ScrollViewer when this one
        // has reached the relevant edge.
        if (Math.Abs(target - currentTarget) < 0.1d)
            return;

        state.StartOffset = scrollViewer.VerticalOffset;
        state.TargetOffset = target;
        state.StartedAt = Stopwatch.GetTimestamp();
        state.IsAnimating = true;

        if (state.RenderingHandler is null)
        {
            state.RenderingHandler = (_, _) => AnimateScroll(scrollViewer, state);
            CompositionTarget.Rendering += state.RenderingHandler;
        }

        e.Handled = true;
    }

    private static void AnimateScroll(ScrollViewer scrollViewer, AnimationState state)
    {
        if (!scrollViewer.IsLoaded)
        {
            StopAnimation(state);
            return;
        }

        var elapsed = (Stopwatch.GetTimestamp() - state.StartedAt) / (double)Stopwatch.Frequency;
        var progress = Math.Clamp(elapsed / AnimationDurationSeconds, 0d, 1d);
        var easedProgress = 1d - Math.Pow(1d - progress, 3d);
        var offset = state.StartOffset + ((state.TargetOffset - state.StartOffset) * easedProgress);

        scrollViewer.ScrollToVerticalOffset(offset);

        if (progress >= 1d)
        {
            scrollViewer.ScrollToVerticalOffset(state.TargetOffset);
            StopAnimation(state);
        }
    }

    private static void StopAnimation(AnimationState state)
    {
        state.IsAnimating = false;

        if (state.RenderingHandler is not null)
        {
            CompositionTarget.Rendering -= state.RenderingHandler;
            state.RenderingHandler = null;
        }
    }
}
