namespace AccessControl.Gateway.Services;

/// <summary>
/// The Gateway refuses to start: the driver settings (commands 11, 19, 12) are not saved, not complete, invalid or not
/// readable (spec §5.3). The message says what to do; it was already logged when this is thrown.
/// </summary>
internal sealed class DriverNotConfiguredException(string message, Exception? innerException = null)
    : Exception(message, innerException);
