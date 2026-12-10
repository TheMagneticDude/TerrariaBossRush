using System;
using terraria.Hotbar;

namespace terraria.Inventory;

public class Inventory
{
    private readonly IHotbarEntry[] _slots;

    public int Count => _slots.Length;

    public event Action Changed;

    public Inventory(int capacity = 30)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _slots = new IHotbarEntry[capacity];

        for (int i = 0; i < capacity; i++)
        {
            _slots[i] = new EmptyHotbarEntry("Empty");
        }
    }

    public IHotbarEntry GetEntry(int slot)
    {
        return _slots[slot];
    }

    public void Clear()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i] = new EmptyHotbarEntry("Empty");
        }

        if (Changed != null)
        {
            Changed.Invoke();
        }
    }

    public bool TryAdd(IHotbarEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (entry is EmptyHotbarEntry || Array.IndexOf(_slots, entry) >= 0)
        {
            return false;
        }

        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] is EmptyHotbarEntry)
            {
                _slots[i] = entry;
                if (Changed != null)
                {
                    Changed.Invoke();
                }
                return true;
            }
        }

        return false;
    }

    public void Swap(int firstSlot, int secondSlot)
    {
        IHotbarEntry firstEntry = _slots[firstSlot];
        IHotbarEntry secondEntry = _slots[secondSlot];

        if (firstSlot == secondSlot)
        {
            return;
        }

        _slots[firstSlot] = secondEntry;
        _slots[secondSlot] = firstEntry;

        if (Changed != null)
        {
            Changed.Invoke();
        }
    }
}
