namespace RunePulseRGB;

internal sealed class OverlayStatus
{
    private Effect current;
    private bool preview;
    private float until;
    private string previous;
    public string Title { get; private set; } = "Idle";
    public string Detail { get; private set; } = "RunePulseRGB";
    public string HudTitle { get; private set; } = "Idle";
    public string HudDetail { get; private set; } = "";
    private string recent = "";

    public void Reset()
    {
        current = Effect.None;
        preview = false;
        previous = null;
        Title = "Idle";
        Detail = "RunePulseRGB";
        HudTitle = "Idle";
        HudDetail = recent = "";
    }

    public void Update(Effect next, bool isPreview, float now)
    {
        if (current != next || preview != isPreview)
        {
            previous = current == Effect.None ? null : "Previous: " + Title;
            recent = current == Effect.None ? "" : "Was " + HudTitle;
            until = now + 3;
            current = next;
            preview = isPreview;
            HudTitle = next switch
            {
                Effect.None => "Idle",
                Effect.FoodExpiring => "Food low",
                Effect.EmptyFood => "Food slot",
                Effect.RestedExpiring => "Rested low",
                Effect.RestedExpired => "Rested lost",
                Effect.RestedGained => "Rested",
                Effect.PowerActivated => "Power",
                Effect.PowerReady => "Power ready",
                Effect.LowStamina => "Low stamina",
                Effect.LowHealth => "Low HP",
                Effect.LowEitr => "Low Eitr",
                Effect.BossDefeated => "Victory",
                Effect.CriticalHit => "Critical",
                Effect.ShieldBreak => "Shield lost",
                Effect.RaidStart => "Raid",
                Effect.RaidEnd => "Raid over",
                _ => next.ToString()
            };
            Title = (preview ? "Preview: " : "") + (next switch
            {
                Effect.None => "Idle",
                Effect.EmptyFood => "EmptyFood - open food slot",
                Effect.FoodExpiring => "FoodExpiring - last minute",
                Effect.RestedExpiring => "RestedExpiring - last minute",
                Effect.Healthy => "Healthy - default light",
                _ => next.ToString()
            });
        }
        Detail = previous != null && now < until ? previous : "RunePulseRGB";
        HudDetail = preview ? "Preview" : now < until ? recent : "";
    }
}
