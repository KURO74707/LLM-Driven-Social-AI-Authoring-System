using System.Collections.Generic;
using TeamBuilding.Social;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CompanyApp
{
    private PrototypeRun quotaRun;
    private RectTransform quotaPanel;
    private readonly Dictionary<Supply, Text> counters = new();
    private Texture2D icons;

    private void BuildQuota()
    {
        quotaRun = game.GetComponent<PrototypeRun>();
        quotaPanel = Panel(hud, 906, 0, 334, 90, Ink);
        // Small point-filtered glyphs keep all four supplies readable without an emoji font.
        icons = new Texture2D(32, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        void Counter(Supply supply, int slot, string color, params byte[] rows)
        {
            int left = (slot % 2) * 154, top = (slot / 2) * 38;
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    icons.SetPixel(slot * 8 + x, 7 - y, (rows[y] & (128 >> x)) != 0 ? Color.white : Color.clear);
            var icon = Box(quotaPanel, supply.ToString(), left + 14, top + 16, 20, 20).gameObject.AddComponent<RawImage>();
            icon.texture = icons;
            icon.uvRect = new Rect(slot * .25f, 0, .25f, 1);
            icon.color = Hex(color);
            counters[supply] = Label(quotaPanel, "", left + 42, top + 6, 132, 40, 18);
        }
        Counter(Supply.Water,     0, "90CFE3",  8, 24, 60, 60, 126, 94, 126, 60);
        Counter(Supply.Food,      1, "F5B77B",  6, 28,  8, 118, 255, 255, 126, 52);
        Counter(Supply.Firewood,  2, "DF916B",  8, 12, 44, 110, 126, 118, 102, 60);
        Counter(Supply.Materials, 3, "F2D16A", 60,102,195, 155, 179, 198, 124, 24);
        icons.Apply(false, true);
        RefreshQuota();
    }

    private void RefreshQuota()
    {
        foreach (var (supply, label) in counters)
        {
            int count = quotaRun.Stash.Count(supply), target = quotaRun.Quota.Target(supply);
            label.text = $"{supply}  {count}/{target}";
            label.color = count >= target ? Mint : Paper;
        }
    }

    private void OnDestroy()
    {
        if (icons) Destroy(icons);
    }
}
