using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Controls;

public sealed class ItemSlotControl : TemplatedControl
{
    public static readonly StyledProperty<ItemSlot?> SlotProperty =
        AvaloniaProperty.Register<ItemSlotControl, ItemSlot?>(nameof(Slot));

    public static readonly StyledProperty<ICommand?> SelectCommandProperty =
        AvaloniaProperty.Register<ItemSlotControl, ICommand?>(nameof(SelectCommand));

    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<ItemSlotControl, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<double> SlotWidthProperty =
        AvaloniaProperty.Register<ItemSlotControl, double>(nameof(SlotWidth), 66);

    public static readonly StyledProperty<double> SlotHeightProperty =
        AvaloniaProperty.Register<ItemSlotControl, double>(nameof(SlotHeight), 58);

    public ItemSlot? Slot
    {
        get => GetValue(SlotProperty);
        set => SetValue(SlotProperty, value);
    }

    public ICommand? SelectCommand
    {
        get => GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    public string Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public double SlotWidth
    {
        get => GetValue(SlotWidthProperty);
        set => SetValue(SlotWidthProperty, value);
    }

    public double SlotHeight
    {
        get => GetValue(SlotHeightProperty);
        set => SetValue(SlotHeightProperty, value);
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        if (Slot is { } slot)
            slot.IsPointerOver = true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        if (Slot is { } slot)
            slot.IsPointerOver = false;
        base.OnPointerExited(e);
    }
}
