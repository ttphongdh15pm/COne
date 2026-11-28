namespace COne.Domain.Documents;

/// <summary>Antivirus result (CT-104). Only Clean files can be downloaded.</summary>
public enum ScanStatus
{
    Pending = 0,
    Clean = 1,
    Infected = 2,
}
