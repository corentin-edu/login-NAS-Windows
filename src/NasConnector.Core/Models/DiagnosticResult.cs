namespace NasConnector.Core.Models;

public enum DiagnosticSeverity
{
    Success,
    Info,
    Warning,
    Error
}

/// <summary>
/// Résultat individuel d'un test de diagnostic réseau ou système.
/// </summary>
public class DiagnosticItem
{
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DiagnosticSeverity Severity { get; set; } = DiagnosticSeverity.Info;
    public long DurationMs { get; set; }
}

/// <summary>
/// Rapport consolidé de diagnostic.
/// </summary>
public class DiagnosticReport
{
    public DateTime ExecutedAt { get; set; } = DateTime.Now;
    public string TargetServer { get; set; } = string.Empty;
    public List<DiagnosticItem> Items { get; set; } = new();

    public bool HasErrors => Items.Any(i => i.Severity == DiagnosticSeverity.Error);
    public bool HasWarnings => Items.Any(i => i.Severity == DiagnosticSeverity.Warning);

    public string ToPlainTextReport()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== RAPPORT DE DIAGNOSTIC NAS CONNECTOR ===");
        sb.AppendLine($"Date d'exécution : {ExecutedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Serveur cible     : {(string.IsNullOrWhiteSpace(TargetServer) ? "Non spécifié" : TargetServer)}");
        sb.AppendLine(new string('-', 50));

        foreach (var item in Items)
        {
            string status = item.Severity switch
            {
                DiagnosticSeverity.Success => "[OK]",
                DiagnosticSeverity.Warning => "[ATTENTION]",
                DiagnosticSeverity.Error => "[ERREUR]",
                _ => "[INFO]"
            };
            sb.AppendLine($"{status,-12} [{item.Category}] {item.Title}");
            if (!string.IsNullOrWhiteSpace(item.Details))
            {
                sb.AppendLine($"             {item.Details}");
            }
        }

        sb.AppendLine(new string('-', 50));
        sb.AppendLine($"Bilan : {(HasErrors ? "Échec détecté" : HasWarnings ? "Avertissements relevés" : "Tous les tests sont au vert")}");
        return sb.ToString();
    }
}

