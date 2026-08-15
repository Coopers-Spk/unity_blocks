using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The six brick colours (spec D4). Deliberately an enum rather than a Color: the app's
/// job is "pick up THAT physical brick", and an arbitrary RGB cannot be matched to a
/// brick in a box.
/// </summary>
public enum BrickColour
{
    Red = 0,
    Blue = 1,
    Yellow = 2,
    Green = 3,
    White = 4,
    Black = 5
}

/// <summary>
/// Maps <see cref="BrickColour"/> to something renderable and something nameable.
/// Adding a seventh colour touches this one asset, not every shape.
///
/// DisplayName exists so later UI can render the colour's name as text alongside the
/// swatch. Six colours including red and green, used as the sole "find this brick"
/// signal, is a real colour-blindness hazard for a guide aimed partly at children;
/// carrying the name in data now costs nothing and leaves that door open.
/// </summary>
[CreateAssetMenu(fileName = "PAL_Duplo", menuName = "DuploMR/Colour Palette")]
public class ColourPalette : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public BrickColour Colour;
        public Color DisplayColour;
        public string DisplayName;

        /// <summary>
        /// Shared material for this colour. Required for the colour to survive a scene
        /// reload — a MaterialPropertyBlock is runtime-only renderer state and is never
        /// serialised, so edit-time tinting silently disappears on entering Play mode.
        /// Populated by "DuploMR/Create Brick Materials".
        /// </summary>
        public Material BrickMaterial;
    }

    [SerializeField] Entry[] m_Entries = DefaultEntries();

    public IReadOnlyList<Entry> Entries => m_Entries;

    public bool TryGet(BrickColour colour, out Entry entry)
    {
        if (m_Entries != null)
        {
            for (var i = 0; i < m_Entries.Length; i++)
            {
                if (m_Entries[i].Colour != colour) continue;
                entry = m_Entries[i];
                return true;
            }
        }

        entry = default;
        return false;
    }

    /// <summary>Display colour, falling back to magenta so a missing entry is obvious on screen.</summary>
    public Color DisplayColourOf(BrickColour colour)
        => TryGet(colour, out var entry) ? entry.DisplayColour : Color.magenta;

    /// <summary>
    /// Shared material for a colour, or null if none has been generated yet.
    /// Callers should fall back to per-renderer tinting when this returns null.
    /// </summary>
    public Material MaterialOf(BrickColour colour)
        => TryGet(colour, out var entry) ? entry.BrickMaterial : null;

    /// <summary>True when every colour has a material — i.e. previews will survive Play mode.</summary>
    public bool HasCompleteMaterials
    {
        get
        {
            foreach (BrickColour colour in Enum.GetValues(typeof(BrickColour)))
                if (MaterialOf(colour) == null) return false;

            return true;
        }
    }

    /// <summary>Display name, falling back to the enum name.</summary>
    public string DisplayNameOf(BrickColour colour)
        => TryGet(colour, out var entry) && !string.IsNullOrEmpty(entry.DisplayName)
            ? entry.DisplayName
            : colour.ToString();

    /// <summary>
    /// Approximate real Duplo colours. Starting values only — worth eyeballing against
    /// the physical bricks once they're to hand, since the point is recognisability.
    /// </summary>
    public static Entry[] DefaultEntries() => new[]
    {
        new Entry { Colour = BrickColour.Red,    DisplayColour = new Color(0.78f, 0.12f, 0.13f), DisplayName = "Red" },
        new Entry { Colour = BrickColour.Blue,   DisplayColour = new Color(0.00f, 0.33f, 0.65f), DisplayName = "Blue" },
        new Entry { Colour = BrickColour.Yellow, DisplayColour = new Color(0.98f, 0.78f, 0.06f), DisplayName = "Yellow" },
        new Entry { Colour = BrickColour.Green,  DisplayColour = new Color(0.13f, 0.55f, 0.24f), DisplayName = "Green" },
        new Entry { Colour = BrickColour.White,  DisplayColour = new Color(0.95f, 0.95f, 0.93f), DisplayName = "White" },
        new Entry { Colour = BrickColour.Black,  DisplayColour = new Color(0.10f, 0.10f, 0.11f), DisplayName = "Black" }
    };
}
