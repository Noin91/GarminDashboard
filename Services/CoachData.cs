namespace GarminDashboard.Services;

/// <summary>Persönliche Trainingsangaben, nur lokal in SQLite.</summary>
public class Profile
{
    public const int SingleId = 1;

    public int Id { get; set; } = SingleId;
    public int? MaxHeartRate { get; set; }
    public int? Ftp { get; set; }
    public DateOnly? FtpTestDate { get; set; }

    /// <summary>Nur eine FTP aus einem Test taugt für Ziele in Watt, nicht die Vorgabe von Garmin.</summary>
    public bool HasTestedFtp => Ftp is not null && FtpTestDate is not null;

    public List<Sport> Sports { get; set; } = [];

    /// <summary>Je ein Eintrag pro Wochentag, beginnend mit Montag.</summary>
    public List<string> Appointments { get; set; } = [.. Enumerable.Repeat("", 7)];
    public List<int?> Minutes { get; set; } = [.. Enumerable.Repeat((int?)null, 7)];

    /// <summary>Freitext, etwa Vorlieben oder Einschränkungen. Ziele stehen im Saisonplan.</summary>
    public string Notes { get; set; } = "";
}

/// <summary>In den Einstellungen gewählte Modelle, sonst gilt appsettings.json.</summary>
public class ModelChoice
{
    public const int SingleId = 1;

    public int Id { get; set; } = SingleId;
    public string? PlanningModel { get; set; }
    public string? ChatModel { get; set; }
}

public class Conversation
{
    public int Id { get; set; }
    public DateTime StartedAt { get; set; }

    /// <summary>Besprochener Trainingstag. Zu jedem Tag gehört höchstens ein Gespräch.</summary>
    public DateOnly? Date { get; set; }

    /// <summary>Nur bei früheren Gesprächen zum ganzen Plan, die nicht mehr angezeigt werden.</summary>
    public int? TrainingPlanId { get; set; }
}

/// <summary>Eine Nachricht, wie sie an die Claude API geht.</summary>
public class ChatMessage
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public bool FromUser { get; set; }

    /// <summary>Text für die Anzeige. Leer bei reinen Tool-Nachrichten.</summary>
    public string Text { get; set; } = "";

    /// <summary>Inhaltsblöcke als JSON-Array.</summary>
    public string Content { get; set; } = "[]";
}

/// <summary>Token-Verbrauch eines Aufrufs.</summary>
public class ApiUsage
{
    public int Id { get; set; }
    public DateTime At { get; set; }
    public string Model { get; set; } = "";
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long CacheReadTokens { get; set; }
    public long CacheWriteTokens { get; set; }
}

public record ChatTurn(bool FromUser, string Text);

/// <summary>Abschnitt "Anthropic" der Konfiguration, bewusst ohne den API-Key.</summary>
public class AnthropicOptions
{
    public string PlanningModel { get; set; } = "";
    public string ChatModel { get; set; } = "";
    /// <summary>Für den 12-Wochen-Plan samt Details der ersten Wochen.</summary>
    public int PlanMaxTokens { get; set; } = 32_000;

    /// <summary>Für Tagesoptionen, Chat und einzelne Details.</summary>
    public int DayMaxTokens { get; set; } = 16_000;

    /// <summary>Preise je Modell. Nur diese Modelle sind auswählbar.</summary>
    public Dictionary<string, ModelPrice> Prices { get; set; } = [];
}

/// <summary>US-Dollar pro Million Tokens.</summary>
public record ModelPrice
{
    public decimal Input { get; init; }
    public decimal Output { get; init; }
    public decimal CacheWrite { get; init; }
    public decimal CacheRead { get; init; }

    public decimal CostOf(ApiUsage usage) =>
        (usage.InputTokens * Input + usage.OutputTokens * Output
            + usage.CacheWriteTokens * CacheWrite + usage.CacheReadTokens * CacheRead) / 1_000_000;
}
