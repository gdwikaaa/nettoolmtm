using NetSwitch.Core.Errors;

namespace NetSwitch.Core.Models;

/// <summary>
/// A validation problem tied to one template field, so the editor form
/// can mark exactly that input (ErrorProvider). Field = property name, e.g. "Gateway".
/// </summary>
public sealed record ValidationError(string Field, AppError Error);
