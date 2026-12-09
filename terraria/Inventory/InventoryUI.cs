using System;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Managers;
using Gum.Wireframe;
using terraria.Hotbar;

namespace terraria.Inventory;

public class InventoryUI : IDisposable
{
    private readonly Inventory _inventory;
    private readonly Panel _panel;
    private readonly Button[] _slotButtons;

    private int _selectedSlot = -1;

    public bool IsOpen => _panel.IsVisible;

    public InventoryUI(Inventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        _inventory = inventory;
        _slotButtons = new Button[inventory.Count];

        const int columns = 10;
        int rows = (inventory.Count + columns - 1) / columns;

        _panel = new Panel
        {
            Width = columns * 112,
            Height = rows * 72,
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.Absolute,
            IsVisible = false
        };

        _panel.Visual.ChildrenLayout = ChildrenLayout.AutoGridHorizontal;

        _panel.Visual.AutoGridHorizontalCells = columns;
        _panel.Visual.AutoGridVerticalCells = rows;

        _panel.AddToRoot();
        _panel.Visual.Anchor(Anchor.Center);

        for (int i = 0; i < inventory.Count; i++)
        {
            int slotIndex = i;

            Button button = new Button
            {
                Width = 108,
                Height = 68,
                WidthUnits = DimensionUnitType.Absolute,
                HeightUnits = DimensionUnitType.Absolute
            };

            button.Click += (sender, args) => HandleSlotClick(slotIndex);

            _slotButtons[i] = button;
            _panel.AddChild(button);
        }

        _inventory.Changed += Refresh;
        Refresh();
    }

    public void Toggle()
    {
        SetVisible(!IsOpen);
    }

    public void SetVisible(bool visible)
    {
        _panel.IsVisible = visible;
        _selectedSlot = -1;
        Refresh();
    }

    private void HandleSlotClick(int slot)
    {
        if (_selectedSlot == -1)
        {
            if (_inventory.GetEntry(slot) is EmptyHotbarEntry)
            {
                return;
            }

            _selectedSlot = slot;
            Refresh();
            return;
        }

        int firstSlot = _selectedSlot;
        _selectedSlot = -1;

        _inventory.Swap(firstSlot, slot);

        Refresh();
    }

    private void Refresh()
    {
        for (int i = 0; i < _slotButtons.Length; i++)
        {
            IHotbarEntry entry = _inventory.GetEntry(i);
            string text = (i + 1).ToString() + "\n" + entry.Name;

            if (i == _selectedSlot)
            {
                text = "> " + text;
            }

            _slotButtons[i].Text = text;
        }
    }

    public void Dispose()
    {
        _inventory.Changed -= Refresh;
        _panel.Visual.RemoveFromRoot();
    }
}