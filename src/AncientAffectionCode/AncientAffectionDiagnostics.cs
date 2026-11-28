using System.Reflection;
using System.Security.Cryptography;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace AncientAffection;

internal static class AncientAffectionDiagnostics
{
    private static readonly Logger Logger = new(MainFile.ModId, LogType.Generic);
    private static string LastSentMultiplayerSignature = "";

    public static void LogStartup()
    {
        try
        {
            CompatibilitySignature signature = CreateLocalSignature();

            Logger.Info(
                "[Compatibility] AncientAffection startup " +
                $"install={signature.InstallKind} " +
                $"dir={signature.Directory} " +
                $"dll={signature.DllHash} " +
                $"manifest={signature.ManifestHash} " +
                $"pck={signature.PckHash} " +
                $"manifestVersion={signature.ManifestVersion}");

            Logger.Info(
                "[Compatibility] Workshop parity reference " +
                "subscribed=Y:\\SteamLibrary\\steamapps\\workshop\\content\\2868840\\3750930021 " +
                "manual=Y:\\SteamLibrary\\steamapps\\common\\Slay the Spire 2\\mods\\AncientAffection " +
                "item=3750930021");
        }
        catch (Exception ex)
        {
            Logger.Warn($"[Compatibility] startup diagnostics failed. {ex.GetType().Name}: {ex.Message}");
        }
    }

    public static void EnsureMultiplayerSignatureSent()
    {
        if (!AncientAffectionMultiplayer.IsCurrentRunRealMultiplayer())
        {
            return;
        }

        try
        {
            CompatibilitySignature signature = CreateLocalSignature();
            string key = signature.ToComparisonKey();
            if (key == LastSentMultiplayerSignature)
            {
                return;
            }

            LastSentMultiplayerSignature = key;
            CustomMessageWrapper.Send(new CompatibilitySignatureMessage(signature));
            Logger.Info($"[Compatibility] sent multiplayer signature. mode={AncientAffectionMultiplayer.NetworkMode()} local={signature.ToLogString()}");
        }
        catch (Exception ex)
        {
            Logger.Warn($"[Compatibility] failed to send multiplayer signature. {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static CompatibilitySignature CreateLocalSignature()
    {
        string dllPath = Assembly.GetExecutingAssembly().Location;
        string directory = Path.GetDirectoryName(dllPath) ?? "";
        string manifestPath = Path.Combine(directory, "AncientAffection.json");
        string pckPath = Path.Combine(directory, "AncientAffection.pck");
        return new CompatibilitySignature
        {
            InstallKind = ClassifyInstallPath(directory),
            Directory = directory,
            DllHash = ShortHash(dllPath),
            ManifestHash = ShortHash(manifestPath),
            PckHash = ShortHash(pckPath),
            ManifestVersion = ReadManifestVersion(manifestPath),
        };
    }

    private static string ClassifyInstallPath(string directory)
    {
        string normalized = directory.Replace('/', '\\');
        if (normalized.Contains("\\workshop\\content\\2868840\\3750930021", StringComparison.OrdinalIgnoreCase))
        {
            return "steam-workshop";
        }

        if (normalized.Contains("\\Slay the Spire 2\\mods\\AncientAffection", StringComparison.OrdinalIgnoreCase))
        {
            return "manual-mods";
        }

        if (normalized.Contains("\\.godot\\mono\\temp\\bin\\", StringComparison.OrdinalIgnoreCase))
        {
            return "dev-build-output";
        }

        return "unknown";
    }

    private static string ShortHash(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return "missing";
            }

            using FileStream stream = File.OpenRead(path);
            byte[] hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash, 0, 6).ToLowerInvariant();
        }
        catch (Exception ex)
        {
            return $"error:{ex.GetType().Name}";
        }
    }

    private static string ReadManifestVersion(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return "missing";
            }

            string text = File.ReadAllText(path);
            System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(
                text,
                "\"version\"\\s*:\\s*\"([^\"]+)\"");
            return match.Success ? match.Groups[1].Value : "unknown";
        }
        catch (Exception ex)
        {
            return $"error:{ex.GetType().Name}";
        }
    }

    private sealed class CompatibilitySignatureMessage : ICustomMessage
    {
        private CompatibilitySignature _signature = new();

        public CompatibilitySignatureMessage()
        {
        }

        public CompatibilitySignatureMessage(CompatibilitySignature signature)
        {
            _signature = signature;
        }

        public bool ShouldBroadcast => true;

        public void HandleMessage(ulong senderId)
        {
            try
            {
                CompatibilitySignature local = CreateLocalSignature();
                if (!string.Equals(local.ToComparisonKey(), _signature.ToComparisonKey(), StringComparison.Ordinal))
                {
                    Logger.Warn(
                        "[Compatibility] AncientAffection build mismatch detected. " +
                        $"sender={senderId} " +
                        $"local={local.ToLogString()} " +
                        $"remote={_signature.ToLogString()} " +
                        "Action: make every player subscribe to the same Workshop item/branch, restart STS2, and avoid mixing manual mods with Workshop copies.");
                    return;
                }

                Logger.Info($"[Compatibility] multiplayer signature matches sender={senderId}. remote={_signature.ToLogString()}");
            }
            catch (Exception ex)
            {
                Logger.Warn($"[Compatibility] failed to compare multiplayer signature from sender={senderId}. {ex.GetType().Name}: {ex.Message}");
            }
        }

        public void Serialize(PacketWriter writer)
        {
            writer.WriteString(_signature.InstallKind);
            writer.WriteString(_signature.Directory);
            writer.WriteString(_signature.DllHash);
            writer.WriteString(_signature.ManifestHash);
            writer.WriteString(_signature.PckHash);
            writer.WriteString(_signature.ManifestVersion);
        }

        public void Deserialize(PacketReader reader)
        {
            _signature = new CompatibilitySignature
            {
                InstallKind = reader.ReadString(),
                Directory = reader.ReadString(),
                DllHash = reader.ReadString(),
                ManifestHash = reader.ReadString(),
                PckHash = reader.ReadString(),
                ManifestVersion = reader.ReadString(),
            };
        }
    }

    private sealed class CompatibilitySignature
    {
        public string InstallKind { get; set; } = "";
        public string Directory { get; set; } = "";
        public string DllHash { get; set; } = "";
        public string ManifestHash { get; set; } = "";
        public string PckHash { get; set; } = "";
        public string ManifestVersion { get; set; } = "";

        public string ToComparisonKey() =>
            string.Join("|", DllHash, ManifestHash, PckHash, ManifestVersion);

        public string ToLogString() =>
            $"install={InstallKind},version={ManifestVersion},dll={DllHash},manifest={ManifestHash},pck={PckHash},dir={Directory}";
    }
}
