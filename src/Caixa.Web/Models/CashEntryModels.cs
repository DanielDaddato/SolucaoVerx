using System.ComponentModel.DataAnnotations;

namespace Caixa.Web.Models;

public enum CashEntryType
{
    Credit,
    Debit
}

public sealed class NewCashEntryForm : IValidatableObject
{
    public CashEntryType Type { get; set; } = CashEntryType.Credit;

    [Range(typeof(decimal), "0.01", "9999999999999999.99", ErrorMessage = "Informe um valor maior que zero.")]
    public decimal Amount { get; set; }

    public DateOnly EntryDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Required(ErrorMessage = "Informe uma descrição.")]
    [StringLength(250, ErrorMessage = "A descrição deve ter no máximo 250 caracteres.")]
    public string Description { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EntryDate == default)
            yield return new ValidationResult("Informe a data do lançamento.", [nameof(EntryDate)]);

        if (decimal.Round(Amount, 2) != Amount)
            yield return new ValidationResult("O valor deve ter no máximo duas casas decimais.", [nameof(Amount)]);

        if (string.IsNullOrWhiteSpace(Description))
            yield return new ValidationResult("Informe uma descrição.", [nameof(Description)]);
    }
}

public sealed record CreateCashEntryRequest(
    CashEntryType Type,
    decimal Amount,
    DateOnly EntryDate,
    string Description);

public sealed record CashEntryResponse(
    Guid Id,
    CashEntryType Type,
    decimal Amount,
    DateOnly EntryDate,
    string Description,
    DateTimeOffset CreatedAt);

public sealed record DailyReportResponse(
    DateOnly Date,
    decimal Credits,
    decimal Debits,
    decimal Balance,
    long EntryCount,
    DateTimeOffset UpdatedAt);
