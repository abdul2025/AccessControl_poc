using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.CardFormats;

public static class CardFormatErrors
{
    public const string NotFound = "CardFormat.NotFound";
    public const string Validation = CardFormat.ValidationErrorCode;
    public const string DuplicateName = "CardFormat.DuplicateName";
    public const string NoFreeNumber = "CardFormat.NoFreeNumber";
    public const string ConcurrencyConflict = "CardFormat.ConcurrencyConflict";

    public const string NotFoundMessage = "The card format was not found.";
    public const string DuplicateNameMessage = "Another card format already uses this name.";
    public const string NoFreeNumberMessage =
        "All 8 card format numbers (0–7) are in use — an access point accepts at most 8 formats. Remove one first.";
    public const string ConcurrencyConflictMessage =
        "This card format was changed by someone else after you opened it. Reload and try again.";
}
