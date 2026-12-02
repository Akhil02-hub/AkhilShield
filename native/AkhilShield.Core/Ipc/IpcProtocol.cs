using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace AkhilShield.Core.Ipc;

public sealed record IpcMessage(string Command, JsonElement? Payload = null);

public sealed record IpcReply(bool Ok, object? Data = null, string? Error = null);

public static class IpcConstants
{
    public const string PipeName = "AkhilShield.Agent.v1";
    public const int MaxMessageBytes = 256 * 1024;
}

public static class PipeSecurityHelper
{
    public static PipeSecurity CreateCurrentUserOnlySecurity()
    {
        var security = new PipeSecurity();
        var currentUser = WindowsIdentity.GetCurrent().User;
        if (currentUser != null)
        {
            security.AddAccessRule(new PipeAccessRule(
                currentUser,
                PipeAccessRights.FullControl,
                AccessControlType.Allow));
        }
        return security;
    }

    public static bool TryValidateMessage(string rawJson, out IpcMessage? message, out string error)
    {
        message = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(rawJson) || Encoding.UTF8.GetByteCount(rawJson) > IpcConstants.MaxMessageBytes)
        {
            error = "Invalid or oversized IPC message.";
            return false;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<IpcMessage>(rawJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            if (parsed == null || string.IsNullOrWhiteSpace(parsed.Command))
            {
                error = "Missing IPC command.";
                return false;
            }
            message = parsed;
            return true;
        }
        catch (JsonException)
        {
            error = "Malformed JSON IPC payload.";
            return false;
        }
    }
}
