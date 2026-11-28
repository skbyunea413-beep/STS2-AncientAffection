using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace AncientAffection;

internal static class AncientAffectionStore
{
    public const string DefaultCharacterKey = "IRONCLAD";
    public const int CurrentRelationshipSchemaVersion = 2;
    public const string NeowKey = "NEOW";
    public const string OrobasKey = "OROBAS";
    public const string NonupeipeKey = "NONUPEIPE";
    public const string PaelKey = "PAEL";
    public const string DarvKey = "DARV";
    public const string TezcataraKey = "TEZCATARA";
    public const string VakuuKey = "VAKUU";
    public const string TanxKey = "TANX";
    public const int MinAffection = -100;
    public const int MaxAffection = 100;
    public const int MarriageProposalAffection = 500;
    public const int MaxStoredAffection = MarriageProposalAffection;
    public const int MerchantMaxAffection = 500;
    public const int MarriageTier = 8;
    public const int MarriageMaxAffectionGain = 25;
    public const int DefaultNeowAscensionChancePercent = 50;
    public const int DefaultNeowAidTriggerChancePercent = 18;
    public const int DefaultAscensionEnemyHpIncreasePercent = 25;
    public const int DefaultAscensionEnemyDamageIncreasePercent = 60;
    public const int HellModeEnemyHpIncreasePercent = 25;
    public const int HellModeEnemyDamageIncreasePercent = 65;

    public static readonly IReadOnlyList<string> StandardCharacterKeys =
    [
        "IRONCLAD",
        "SILENT",
        "DEFECT",
        "REGENT",
        "NECROBINDER",
    ];

    public static readonly IReadOnlyList<string> AncientKeys =
    [
        NeowKey,
        OrobasKey,
        NonupeipeKey,
        PaelKey,
        DarvKey,
        TezcataraKey,
        VakuuKey,
        TanxKey,
    ];

    private const string FileName = "ancient_affection.json";

    private static readonly object SyncLock = new();
    private static readonly FieldInfo? SaveStoreField = AccessTools.Field(typeof(SaveManager), "_saveStore");
    private static readonly PropertyInfo? RunManagerStateProperty = AccessTools.Property(typeof(RunManager), "State");
    private static readonly FieldInfo? AncientLayoutEventField = AccessTools.Field(typeof(NEventLayout), "_event");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger = new(MainFile.ModId, LogType.Generic);

    public static string NormalizeCharacterKey(string? characterKey)
    {
        if (string.IsNullOrWhiteSpace(characterKey))
        {
            return DefaultCharacterKey;
        }

        string trimmed = characterKey.Trim().ToUpperInvariant();
        return trimmed switch
        {
            "IC" or "아이언클래드" => "IRONCLAD",
            "사일런트" => "SILENT",
            "디펙트" => "DEFECT",
            "리젠트" => "REGENT",
            "네크로바인더" => "NECROBINDER",
            _ => trimmed,
        };
    }

    public static string NormalizeAncientKey(string? ancientKey) =>
        string.IsNullOrWhiteSpace(ancientKey) ? NeowKey : ancientKey.Trim().ToUpperInvariant();

    public static string ResolveCharacterKey(Player? player)
    {
        string? entry = player?.Character?.Id.Entry;
        return !string.IsNullOrWhiteSpace(entry)
            ? NormalizeCharacterKey(entry)
            : ResolveCurrentCharacterKey();
    }

    public static string ResolveCurrentCharacterKey()
    {
        try
        {
            if (RunManager.Instance is { IsInProgress: true } runManager &&
                RunManagerStateProperty?.GetValue(runManager) is RunState state)
            {
                Player? player = LocalContext.GetMe(state) ?? state.Players.FirstOrDefault();
                string? entry = player?.Character?.Id.Entry;
                if (!string.IsNullOrWhiteSpace(entry))
                {
                    return NormalizeCharacterKey(entry);
                }
            }

            if (NEventRoom.Instance?.Layout is NAncientEventLayout layout &&
                GodotObject.IsInstanceValid(layout) &&
                AncientLayoutEventField?.GetValue(layout) is MegaCrit.Sts2.Core.Models.EventModel evt &&
                evt.Owner?.Character?.Id.Entry is { Length: > 0 } layoutEntry)
            {
                return NormalizeCharacterKey(layoutEntry);
            }
        }
        catch
        {
            // Ignore transient UI/run state lookup failures outside an active run.
        }

        return DefaultCharacterKey;
    }

    public static IReadOnlyList<string> GetKnownCharacterKeys()
    {
        RegisterDataStore();

        var ordered = new List<string>(StandardCharacterKeys);
        var seen = new HashSet<string>(StandardCharacterKeys, StringComparer.OrdinalIgnoreCase);

        void AddIfNew(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            string normalized = NormalizeCharacterKey(candidate);
            if (seen.Add(normalized))
            {
                ordered.Add(normalized);
            }
        }

        AddIfNew(ResolveCurrentCharacterKey());
        TryModifyData(data =>
        {
            foreach (string compositeKey in data.AffectionByCharacterAncient.Keys
                .Concat(data.MarriedByCharacterAncient.Keys)
                .Concat(data.StoryStageByCharacterAncient.Keys))
            {
                int sep = compositeKey.IndexOf(':');
                if (sep > 0)
                {
                    AddIfNew(compositeKey[..sep]);
                }
            }
        });

        return ordered;
    }

    private static string RelationshipKey(string? ancientKey, string? characterKey = null) =>
        $"{NormalizeCharacterKey(characterKey ?? ResolveCurrentCharacterKey())}:{NormalizeAncientKey(ancientKey)}";

    private static bool _profileSubscribed;
    private static string? _loadedPath;
    private static Data? _cachedData;

    private static string FallbackPath => Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
        "SlayTheSpire2",
        MainFile.ModId,
        FileName);

    public static bool AffectionRelicUpgradesEnabled
    {
        get
        {
            RegisterDataStore();

            bool enabled = true;
            TryModifyData(data =>
            {
                enabled = data.AffectionRelicUpgradesEnabled;
            });
            return enabled;
        }
    }

    public static bool RedChoicesDisabled
    {
        get
        {
            RegisterDataStore();

            bool disabled = false;
            TryModifyData(data =>
            {
                disabled = data.RedChoicesDisabled;
            });
            return disabled;
        }
    }

    public static bool SpeechBubblesEnabled
    {
        get
        {
            RegisterDataStore();

            bool enabled = true;
            TryModifyData(data =>
            {
                enabled = data.SpeechBubblesEnabled;
            });
            return enabled;
        }
    }

    public static bool WaifuIntegrationEnabled
    {
        get
        {
            RegisterDataStore();

            bool enabled = true;
            TryModifyData(data =>
            {
                enabled = data.WaifuIntegrationEnabled;
            });
            return enabled;
        }
    }

    public static bool WaifuTouchAffectionEnabled
    {
        get
        {
            RegisterDataStore();

            bool enabled = true;
            TryModifyData(data =>
            {
                enabled = data.WaifuTouchAffectionEnabled;
            });
            return enabled;
        }
    }

    public static int NeowAscensionChancePercent
    {
        get
        {
            RegisterDataStore();

            int chance = DefaultNeowAscensionChancePercent;
            TryModifyData(data =>
            {
                chance = data.NeowAscensionChancePercent ?? DefaultNeowAscensionChancePercent;
            });
            return chance;
        }
    }

    public static int NeowAidTriggerChancePercent
    {
        get
        {
            RegisterDataStore();

            int chance = DefaultNeowAidTriggerChancePercent;
            TryModifyData(data =>
            {
                chance = data.NeowAidTriggerChancePercent ?? DefaultNeowAidTriggerChancePercent;
            });
            return chance;
        }
    }

    public static int AscensionEnemyHpIncreasePercent
    {
        get
        {
            RegisterDataStore();

            int percent = DefaultAscensionEnemyHpIncreasePercent;
            TryModifyData(data =>
            {
                percent = data.AscensionEnemyHpIncreasePercent ?? DefaultAscensionEnemyHpIncreasePercent;
            });
            return percent;
        }
    }

    public static int AscensionEnemyDamageIncreasePercent
    {
        get
        {
            RegisterDataStore();

            int percent = DefaultAscensionEnemyDamageIncreasePercent;
            TryModifyData(data =>
            {
                percent = data.AscensionEnemyDamageIncreasePercent ?? DefaultAscensionEnemyDamageIncreasePercent;
            });
            return percent;
        }
    }

    public static bool AscensionEnemyBuffEffectsEnabled
    {
        get
        {
            RegisterDataStore();

            bool enabled = true;
            TryModifyData(data =>
            {
                enabled = data.AscensionEnemyBuffEffectsEnabled;
            });
            return enabled;
        }
    }

    public static bool HellModeEnabled
    {
        get
        {
            RegisterDataStore();

            bool enabled = false;
            TryModifyData(data =>
            {
                enabled = data.HellModeEnabled;
            });
            return enabled;
        }
    }

    public static bool SetRedChoicesDisabled(bool disabled)
    {
        RegisterDataStore();

        bool previous = false;
        bool modified = TryModifyData(data =>
        {
            previous = data.RedChoicesDisabled;
            data.RedChoicesDisabled = disabled;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static bool SetSpeechBubblesEnabled(bool enabled)
    {
        RegisterDataStore();

        bool previous = true;
        bool modified = TryModifyData(data =>
        {
            previous = data.SpeechBubblesEnabled;
            data.SpeechBubblesEnabled = enabled;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static bool SetWaifuIntegrationEnabled(bool enabled)
    {
        RegisterDataStore();

        bool previous = true;
        bool modified = TryModifyData(data =>
        {
            previous = data.WaifuIntegrationEnabled;
            data.WaifuIntegrationEnabled = enabled;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static bool SetWaifuTouchAffectionEnabled(bool enabled)
    {
        RegisterDataStore();

        bool previous = true;
        bool modified = TryModifyData(data =>
        {
            previous = data.WaifuTouchAffectionEnabled;
            data.WaifuTouchAffectionEnabled = enabled;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static bool SetAffectionRelicUpgradesEnabled(bool enabled)
    {
        RegisterDataStore();

        bool previous = true;
        bool modified = TryModifyData(data =>
        {
            previous = data.AffectionRelicUpgradesEnabled;
            data.AffectionRelicUpgradesEnabled = enabled;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static int SetNeowAscensionChancePercent(int percent)
    {
        RegisterDataStore();

        int clamped = Math.Clamp(percent, 0, 100);
        int previous = DefaultNeowAscensionChancePercent;
        bool modified = TryModifyData(data =>
        {
            previous = data.NeowAscensionChancePercent ?? DefaultNeowAscensionChancePercent;
            data.NeowAscensionChancePercent = clamped;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static int SetNeowAidTriggerChancePercent(int percent)
    {
        RegisterDataStore();

        int clamped = Math.Clamp(percent, 0, 100);
        int previous = DefaultNeowAidTriggerChancePercent;
        bool modified = TryModifyData(data =>
        {
            previous = data.NeowAidTriggerChancePercent ?? DefaultNeowAidTriggerChancePercent;
            data.NeowAidTriggerChancePercent = clamped;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static int SetAscensionEnemyHpIncreasePercent(int percent)
    {
        RegisterDataStore();

        int clamped = Math.Clamp(percent, 0, 300);
        int previous = DefaultAscensionEnemyHpIncreasePercent;
        bool modified = TryModifyData(data =>
        {
            previous = data.AscensionEnemyHpIncreasePercent ?? DefaultAscensionEnemyHpIncreasePercent;
            data.AscensionEnemyHpIncreasePercent = clamped;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static int SetAscensionEnemyDamageIncreasePercent(int percent)
    {
        RegisterDataStore();

        int clamped = Math.Clamp(percent, 0, 300);
        int previous = DefaultAscensionEnemyDamageIncreasePercent;
        bool modified = TryModifyData(data =>
        {
            previous = data.AscensionEnemyDamageIncreasePercent ?? DefaultAscensionEnemyDamageIncreasePercent;
            data.AscensionEnemyDamageIncreasePercent = clamped;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static bool SetAscensionEnemyBuffEffectsEnabled(bool enabled)
    {
        RegisterDataStore();

        bool previous = true;
        bool modified = TryModifyData(data =>
        {
            previous = data.AscensionEnemyBuffEffectsEnabled;
            data.AscensionEnemyBuffEffectsEnabled = enabled;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static bool SetHellModeEnabled(bool enabled)
    {
        RegisterDataStore();

        bool previous = false;
        bool modified = TryModifyData(data =>
        {
            previous = data.HellModeEnabled;
            data.HellModeEnabled = enabled;
        });
        if (modified)
        {
            SaveData();
        }
        return previous;
    }

    public static Birthday? GetBirthday()
    {
        RegisterDataStore();

        Birthday? birthday = null;
        TryModifyData(data =>
        {
            if (IsValidBirthday(data.BirthdayMonth, data.BirthdayDay))
            {
                birthday = new Birthday(data.BirthdayMonth, data.BirthdayDay);
            }
        });
        return birthday;
    }

    public static bool SetBirthday(int month, int day)
    {
        RegisterDataStore();

        if (!IsValidBirthday(month, day))
        {
            return false;
        }

        bool modified = TryModifyData(data =>
        {
            data.BirthdayMonth = month;
            data.BirthdayDay = day;
        });
        if (modified)
        {
            SaveData();
        }
        return modified;
    }

    public static void ClearBirthday()
    {
        RegisterDataStore();

        if (TryModifyData(data =>
        {
            data.BirthdayMonth = 0;
            data.BirthdayDay = 0;
        }))
        {
            SaveData();
        }
    }

    public static bool IsBirthdayToday(DateTime? now = null)
    {
        RegisterDataStore();

        bool isBirthday = false;
        DateTime today = (now ?? DateTime.Now).Date;
        TryModifyData(data =>
        {
            isBirthday = IsBirthdayToday(data, today);
        });
        return isBirthday;
    }

    public static void RegisterDataStore()
    {
        lock (SyncLock)
        {
            TrySubscribeProfileChanged();
        }
    }

    private static bool TryModifyData(Action<Data> modifier)
    {
        lock (SyncLock)
        {
            try
            {
                TrySubscribeProfileChanged();
                Data data = EnsureLoadedDataLocked(out _);
                modifier(data);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Warn($"[AffectionStore] storage modification failed. {ex.GetType().Name}: {ex.Message}");
                return false;
            }
        }
    }

    private static void SaveData()
    {
        lock (SyncLock)
        {
            try
            {
                TrySubscribeProfileChanged();
                Data data = EnsureLoadedDataLocked(out string targetPath);
                SaveDataLocked(data, targetPath);
            }
            catch (Exception ex)
            {
                Logger.Warn($"[AffectionStore] storage save failed. {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    private static void SaveDataLocked(Data data, string targetPath)
    {
        string? directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tmpPath = targetPath + ".tmp";
        string backupPath = targetPath + ".backup";
        string json = JsonSerializer.Serialize(data, JsonOptions);
        File.WriteAllText(tmpPath, json);
        if (File.Exists(targetPath))
        {
            File.Copy(targetPath, backupPath, overwrite: true);
        }
        File.Move(tmpPath, targetPath, overwrite: true);
    }

    private static Data EnsureLoadedDataLocked(out string targetPath)
    {
        targetPath = ResolveCurrentStoragePath();
        if (_cachedData != null && string.Equals(_loadedPath, targetPath, StringComparison.OrdinalIgnoreCase))
        {
            return _cachedData;
        }

        _cachedData = LoadDataFromPath(targetPath);
        _loadedPath = targetPath;
        if (_cachedData.RelationshipSchemaVersion < CurrentRelationshipSchemaVersion)
        {
            ClearAllRelationshipData(_cachedData);
            _cachedData.RelationshipSchemaVersion = CurrentRelationshipSchemaVersion;
            try
            {
                SaveDataLocked(_cachedData, targetPath);
            }
            catch (Exception ex)
            {
                Logger.Warn($"[AffectionStore] failed to persist schema v{CurrentRelationshipSchemaVersion} reset. {ex.GetType().Name}: {ex.Message}");
            }

            Logger.Info($"[AffectionStore] Migrated profile to per-character schema v{CurrentRelationshipSchemaVersion} and reset all ancient relationships.");
        }

        return _cachedData;
    }

    private static void ClearAllRelationshipData(Data data)
    {
        data.AffectionByAncient.Clear();
        data.MarriedByAncient.Clear();
        data.MarriageDepthByAncient.Clear();
        data.MaxAffectionByAncient.Clear();

        data.AffectionByCharacterAncient.Clear();
        data.MarriedByCharacterAncient.Clear();
        data.MarriageDepthByCharacterAncient.Clear();
        data.MaxAffectionByCharacterAncient.Clear();
        data.StoryStageByCharacterAncient.Clear();
        data.SeenStoryScenes.Clear();
    }

    private static Data LoadDataFromPath(string targetPath)
    {
        string backupPath = targetPath + ".backup";
        if (TryDeserializeFile(targetPath, out Data? primary))
        {
            return primary!;
        }

        if (File.Exists(backupPath) && TryDeserializeFile(backupPath, out Data? backup))
        {
            Logger.Warn($"[AffectionStore] recovered data from backup at '{backupPath}'.");
            return backup!;
        }

        return new Data();
    }

    private static bool TryDeserializeFile(string path, out Data? data)
    {
        data = null;
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            data = JsonSerializer.Deserialize<Data>(File.ReadAllText(path));
            return data != null;
        }
        catch (Exception ex)
        {
            Logger.Warn($"[AffectionStore] failed to deserialize '{path}'. {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    private static string ResolveCurrentStoragePath()
    {
        try
        {
            SaveManager? saveManager = SaveManager.Instance;
            if (saveManager != null && saveManager.IsProfileInitialized)
            {
                int profileId = saveManager.CurrentProfileId;
                string? accountRoot = null;
                try
                {
                    if (SaveStoreField?.GetValue(saveManager) is ISaveStore saveStore)
                    {
                        accountRoot = saveStore.GetFullPath(string.Empty);
                    }
                }
                catch
                {
                    // Fall back to UserDataPathProvider when save store isn't accessible.
                }

                if (string.IsNullOrWhiteSpace(accountRoot))
                {
                    accountRoot = UserDataPathProvider.GetAccountScopedBasePath(null, null, null);
                }

                accountRoot = accountRoot.Replace('\\', '/').TrimEnd('/');
                string userPath = $"{accountRoot}/mod_data/{MainFile.ModId}/{UserDataPathProvider.GetProfileDir(profileId)}/{FileName}";
                return userPath.StartsWith("user://", StringComparison.OrdinalIgnoreCase)
                    ? ProjectSettings.GlobalizePath(userPath)
                    : Path.GetFullPath(userPath);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"[AffectionStore] failed to resolve profile storage path; using fallback. {ex.GetType().Name}: {ex.Message}");
        }

        return FallbackPath;
    }

    private static void TrySubscribeProfileChanged()
    {
        if (_profileSubscribed)
        {
            return;
        }

        try
        {
            SaveManager? saveManager = SaveManager.Instance;
            if (saveManager != null)
            {
                saveManager.ProfileIdChanged += OnProfileIdChanged;
                _profileSubscribed = true;
            }
        }
        catch
        {
            // SaveManager may not be initialized yet during mod initialization.
        }
    }

    private static void OnProfileIdChanged(int _)
    {
        lock (SyncLock)
        {
            _loadedPath = null;
            _cachedData = null;
        }
    }

    public static AffectionChange Increment(string ancientKey, int amount, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        var change = new AffectionChange(0, 0, 0);
        bool modified = TryModifyData(data =>
        {
            int current = GetValue(data, relKey);
            int value = Math.Clamp(current + amount, MinAffection, GetMaxStoredAffection(data, relKey));
            change = new AffectionChange(current, value, value - current);
            data.AffectionByCharacterAncient[relKey] = value;
        });
        if (modified)
        {
            SaveData();
        }
        return change;
    }

    public static AffectionChange Set(string ancientKey, int value, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        var change = new AffectionChange(0, 0, 0);
        bool modified = TryModifyData(data =>
        {
            int current = GetValue(data, relKey);
            int clamped = Math.Clamp(value, MinAffection, GetMaxStoredAffection(data, relKey));
            change = new AffectionChange(current, clamped, clamped - current);
            data.AffectionByCharacterAncient[relKey] = clamped;
        });
        if (modified)
        {
            SaveData();
        }
        return change;
    }

    public static int Get(string ancientKey, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        int value = 0;
        TryModifyData(data =>
        {
            data.AffectionByCharacterAncient.TryGetValue(relKey, out value);
        });
        return value;
    }

    public static int GetMaxStoredAffection(string ancientKey, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        int max = MaxStoredAffection;
        TryModifyData(data =>
        {
            max = GetMaxStoredAffection(data, relKey);
        });
        return max;
    }

    public static bool IsMarried(string ancientKey, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        bool isMarried = false;
        TryModifyData(data =>
        {
            data.MarriedByCharacterAncient.TryGetValue(relKey, out isMarried);
        });
        return isMarried;
    }

    public static void SetMarried(string ancientKey, bool married, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        if (TryModifyData(data =>
        {
            if (married)
            {
                data.MarriedByCharacterAncient[relKey] = true;
                data.MaxAffectionByCharacterAncient[relKey] = Math.Max(GetMaxStoredAffection(data, relKey), MarriageProposalAffection);
                data.AffectionByCharacterAncient[relKey] = Math.Max(GetValue(data, relKey), MarriageProposalAffection);
                return;
            }

            data.MarriedByCharacterAncient.Remove(relKey);
            data.MarriageDepthByCharacterAncient.Remove(relKey);
            data.MaxAffectionByCharacterAncient.Remove(relKey);
        }))
        {
            SaveData();
        }
    }

    public static int GetGiftCount(string ancientKey)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(ancientKey))
        {
            return 0;
        }

        int count = 0;
        TryModifyData(data =>
        {
            data.GiftCountByAncient.TryGetValue(ancientKey, out count);
        });
        return Math.Max(0, count);
    }

    public static int AddGift(string ancientKey, int amount = 1)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(ancientKey) || amount <= 0)
        {
            return GetGiftCount(ancientKey);
        }

        int updated = 0;
        bool modified = TryModifyData(data =>
        {
            data.GiftCountByAncient.TryGetValue(ancientKey, out int current);
            updated = Math.Max(0, current) + amount;
            data.GiftCountByAncient[ancientKey] = updated;
        });
        if (modified)
        {
            SaveData();
        }
        return updated;
    }

    public static bool ConsumeGift(string ancientKey, int amount = 1)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(ancientKey) || amount <= 0)
        {
            return false;
        }

        bool consumed = false;
        bool modified = TryModifyData(data =>
        {
            if (!data.GiftCountByAncient.TryGetValue(ancientKey, out int current) || current < amount)
            {
                return;
            }

            int remaining = current - amount;
            if (remaining <= 0)
            {
                data.GiftCountByAncient.Remove(ancientKey);
            }
            else
            {
                data.GiftCountByAncient[ancientKey] = remaining;
            }

            consumed = true;
        });
        if (modified && consumed)
        {
            SaveData();
        }
        return consumed;
    }

    public static void SetGiftCount(string ancientKey, int count)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(ancientKey))
        {
            return;
        }

        int clamped = Math.Max(0, count);
        bool modified = TryModifyData(data =>
        {
            if (clamped == 0)
            {
                data.GiftCountByAncient.Remove(ancientKey);
            }
            else
            {
                data.GiftCountByAncient[ancientKey] = clamped;
            }
        });
        if (modified)
        {
            SaveData();
        }
    }

    public static int GetMarriageDepth(string ancientKey, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        int depth = 0;
        TryModifyData(data =>
        {
            data.MarriageDepthByCharacterAncient.TryGetValue(relKey, out depth);
        });
        return depth;
    }

    public static int IncrementMarriageDepth(string ancientKey, int amount, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        int depth = 0;
        bool modified = TryModifyData(data =>
        {
            data.MarriageDepthByCharacterAncient.TryGetValue(relKey, out int current);
            depth = Math.Max(0, current + amount);
            data.MarriageDepthByCharacterAncient[relKey] = depth;
        });
        if (modified)
        {
            SaveData();
        }
        return depth;
    }

    public static int IncreaseMarriageMaxAffection(string ancientKey, int amount = MarriageMaxAffectionGain, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        int max = MaxStoredAffection;
        bool modified = TryModifyData(data =>
        {
            int current = GetMaxStoredAffection(data, relKey);
            max = Math.Max(MaxStoredAffection, current + amount);
            data.MaxAffectionByCharacterAncient[relKey] = max;
        });
        if (modified)
        {
            SaveData();
        }
        return max;
    }

    public static AffectionChange ResetRelationship(string ancientKey, int affectionValue = 0, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        var change = new AffectionChange(0, 0, 0);
        bool modified = TryModifyData(data =>
        {
            int current = GetValue(data, relKey);
            int clamped = Math.Clamp(affectionValue, MinAffection, GetMaxStoredAffection(data, relKey));
            change = new AffectionChange(current, clamped, clamped - current);
            data.AffectionByCharacterAncient[relKey] = clamped;
            data.MarriedByCharacterAncient.Remove(relKey);
            data.MarriageDepthByCharacterAncient.Remove(relKey);
            data.MaxAffectionByCharacterAncient.Remove(relKey);
            data.StoryStageByCharacterAncient.Remove(relKey);
        });
        if (modified)
        {
            SaveData();
        }
        return change;
    }

    public static void ResetAllRelationships(string? characterKey = null)
    {
        RegisterDataStore();

        bool modified = TryModifyData(data =>
        {
            if (string.IsNullOrWhiteSpace(characterKey))
            {
                ClearAllRelationshipData(data);
                data.RelationshipSchemaVersion = CurrentRelationshipSchemaVersion;
                return;
            }

            string prefix = $"{NormalizeCharacterKey(characterKey)}:";
            RemoveByPrefix(data.AffectionByCharacterAncient, prefix);
            RemoveByPrefix(data.MarriedByCharacterAncient, prefix);
            RemoveByPrefix(data.MarriageDepthByCharacterAncient, prefix);
            RemoveByPrefix(data.MaxAffectionByCharacterAncient, prefix);
            RemoveByPrefix(data.StoryStageByCharacterAncient, prefix);
            data.SeenStoryScenes.RemoveWhere(id => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        });
        if (modified)
        {
            SaveData();
        }
    }

    public static int GetStoryStage(string ancientKey, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        int stage = 0;
        TryModifyData(data =>
        {
            data.StoryStageByCharacterAncient.TryGetValue(relKey, out stage);
        });
        return Math.Max(0, stage);
    }

    public static int SetStoryStage(string ancientKey, int stage, string? characterKey = null)
    {
        RegisterDataStore();

        string relKey = RelationshipKey(ancientKey, characterKey);
        int clamped = Math.Max(0, stage);
        bool modified = TryModifyData(data =>
        {
            data.StoryStageByCharacterAncient[relKey] = clamped;
        });
        if (modified)
        {
            SaveData();
        }
        return clamped;
    }

    public static bool HasSeenStoryScene(string sceneId, string? characterKey = null)
    {
        RegisterDataStore();
        if (string.IsNullOrWhiteSpace(sceneId))
        {
            return false;
        }

        string scoped = $"{NormalizeCharacterKey(characterKey ?? ResolveCurrentCharacterKey())}:{sceneId}";
        bool seen = false;
        TryModifyData(data =>
        {
            seen = data.SeenStoryScenes.Contains(scoped);
        });
        return seen;
    }

    public static void MarkStorySceneSeen(string sceneId, string? characterKey = null)
    {
        RegisterDataStore();
        if (string.IsNullOrWhiteSpace(sceneId))
        {
            return;
        }

        string scoped = $"{NormalizeCharacterKey(characterKey ?? ResolveCurrentCharacterKey())}:{sceneId}";
        bool modified = TryModifyData(data =>
        {
            data.SeenStoryScenes.Add(scoped);
        });
        if (modified)
        {
            SaveData();
        }
    }

    public static void UnmarkStorySceneSeen(string sceneId, string? characterKey = null)
    {
        RegisterDataStore();
        if (string.IsNullOrWhiteSpace(sceneId))
        {
            return;
        }

        string scoped = $"{NormalizeCharacterKey(characterKey ?? ResolveCurrentCharacterKey())}:{sceneId}";
        bool modified = TryModifyData(data =>
        {
            data.SeenStoryScenes.Remove(scoped);
        });
        if (modified)
        {
            SaveData();
        }
    }

    public static IReadOnlyList<string> GetSeenStoryScenes(string? characterKey = null)
    {
        RegisterDataStore();

        string prefix = $"{NormalizeCharacterKey(characterKey ?? ResolveCurrentCharacterKey())}:";
        var scenes = new List<string>();
        TryModifyData(data =>
        {
            scenes.AddRange(data.SeenStoryScenes
                .Where(id => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Select(id => id[prefix.Length..])
                .OrderBy(id => id, StringComparer.OrdinalIgnoreCase));
        });
        return scenes;
    }

    public static void ResetStoryProgress(string ancientKey, string? characterKey = null)
    {
        RegisterDataStore();

        string normalizedChar = NormalizeCharacterKey(characterKey ?? ResolveCurrentCharacterKey());
        string charPrefix = $"{normalizedChar}:";
        bool resetAllAncients = string.Equals(ancientKey, "ALL", StringComparison.OrdinalIgnoreCase);
        string relKey = RelationshipKey(ancientKey, normalizedChar);
        bool modified = TryModifyData(data =>
        {
            if (resetAllAncients)
            {
                RemoveByPrefix(data.StoryStageByCharacterAncient, charPrefix);
            }
            else
            {
                data.StoryStageByCharacterAncient.Remove(relKey);
            }

            data.SeenStoryScenes.RemoveWhere(id => id.StartsWith(charPrefix, StringComparison.OrdinalIgnoreCase));
        });
        if (modified)
        {
            SaveData();
        }
    }

    private static void RemoveByPrefix<TValue>(Dictionary<string, TValue> dict, string prefix)
    {
        foreach (string key in dict.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            dict.Remove(key);
        }
    }

    public static AffectionChange IncrementMerchantAffection(int amount)
    {
        RegisterDataStore();

        var change = new AffectionChange(0, 0, 0);
        bool modified = TryModifyData(data =>
        {
            int current = data.MerchantAffection;
            int value = Math.Clamp(current + amount, 0, MerchantMaxAffection);
            change = new AffectionChange(current, value, value - current);
            data.MerchantAffection = value;
        });
        if (modified)
        {
            SaveData();
        }

        return change;
    }

    public static int GetMerchantAffection()
    {
        RegisterDataStore();

        int value = 0;
        TryModifyData(data =>
        {
            value = data.MerchantAffection;
        });
        return value;
    }

    public static int SetMerchantAffection(int affection)
    {
        RegisterDataStore();

        int value = Math.Clamp(affection, 0, MerchantMaxAffection);
        bool modified = TryModifyData(data => data.MerchantAffection = value);
        if (modified)
        {
            SaveData();
        }

        return value;
    }

    public static bool IsAscensionRewardRelicEnabled(string key, bool defaultValue = true)
    {
        RegisterDataStore();
        bool enabled = defaultValue;
        TryModifyData(data =>
        {
            if (data.AscensionRewardRelicEnabledByKey.TryGetValue(key, out bool savedValue))
            {
                enabled = savedValue;
            }
        });
        return enabled;
    }

    public static void SetAscensionRewardRelicEnabled(string key, bool enabled)
    {
        RegisterDataStore();
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        bool modified = TryModifyData(data => data.AscensionRewardRelicEnabledByKey[key] = enabled);
        if (modified)
        {
            SaveData();
        }
    }

    public static bool HasMerchantBargainBeenUsed(string runKey)
    {
        RegisterDataStore();
        bool used = false;
        TryModifyData(data => used = data.MerchantBargainUsedRunKeys.Contains(runKey));
        return used;
    }

    public static int? GetMerchantBargainPrice(string entryKey)
    {
        RegisterDataStore();
        int? price = null;
        TryModifyData(data =>
        {
            if (data.MerchantBargainPriceByEntry.TryGetValue(entryKey, out int savedPrice))
            {
                price = savedPrice;
            }
        });
        return price;
    }

    public static void MarkMerchantBargain(string runKey, string entryKey, int price)
    {
        RegisterDataStore();
        if (string.IsNullOrWhiteSpace(runKey) || string.IsNullOrWhiteSpace(entryKey))
        {
            return;
        }

        bool modified = TryModifyData(data =>
        {
            data.MerchantBargainUsedRunKeys.Add(runKey);
            data.MerchantBargainPriceByEntry[entryKey] = Math.Max(0, price);
        });
        if (modified)
        {
            SaveData();
        }
    }

    public static bool HasMerchantFavorAttempt(string attemptKey)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(attemptKey))
        {
            return false;
        }

        bool hasAttempt = false;
        TryModifyData(data =>
        {
            hasAttempt = data.MerchantFavorAttemptKeys.Contains(attemptKey);
        });
        return hasAttempt;
    }

    public static int? GetMerchantFavorPaidGoldAfter(string attemptKey)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(attemptKey))
        {
            return null;
        }

        int? goldAfter = null;
        TryModifyData(data =>
        {
            if (data.MerchantFavorPaidGoldAfterByAttempt.TryGetValue(attemptKey, out int value))
            {
                goldAfter = value;
            }
        });
        return goldAfter;
    }

    public static string? GetMerchantFavorResult(string attemptKey)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(attemptKey))
        {
            return null;
        }

        string? result = null;
        TryModifyData(data =>
        {
            if (data.MerchantFavorResultByAttempt.TryGetValue(attemptKey, out string? value))
            {
                result = value;
            }
        });
        return result;
    }

    public static void MarkMerchantFavorAttempt(string attemptKey, int? paidGoldAfter = null, string? result = null)
    {
        RegisterDataStore();

        if (string.IsNullOrWhiteSpace(attemptKey))
        {
            return;
        }

        bool modified = TryModifyData(data =>
        {
            data.MerchantFavorAttemptKeys.Add(attemptKey);
            if (paidGoldAfter.HasValue)
            {
                data.MerchantFavorPaidGoldAfterByAttempt[attemptKey] = Math.Max(0, paidGoldAfter.Value);
            }

            if (!string.IsNullOrWhiteSpace(result))
            {
                data.MerchantFavorResultByAttempt[attemptKey] = result;
            }
        });
        if (modified)
        {
            SaveData();
        }
    }

    private static int GetValue(Data data, string relationshipKey)
    {
        data.AffectionByCharacterAncient.TryGetValue(relationshipKey, out int value);
        return value;
    }

    private static int GetMaxStoredAffection(Data data, string relationshipKey)
    {
        if (data.MaxAffectionByCharacterAncient.TryGetValue(relationshipKey, out int max))
        {
            return Math.Max(MaxStoredAffection, max);
        }

        return MaxStoredAffection;
    }

    public static bool IsValidBirthday(int month, int day) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DaysInBirthdayMonth(month);

    private static bool IsBirthdayToday(Data data, DateTime today)
    {
        if (!IsValidBirthday(data.BirthdayMonth, data.BirthdayDay))
        {
            return false;
        }

        int effectiveDay = data.BirthdayDay;
        if (data.BirthdayMonth == 2 && data.BirthdayDay == 29 && !DateTime.IsLeapYear(today.Year))
        {
            effectiveDay = 28;
        }

        return today.Month == data.BirthdayMonth && today.Day == effectiveDay;
    }

    private static int DaysInBirthdayMonth(int month) =>
        month == 2 ? 29 : DateTime.DaysInMonth(2024, month);

    public sealed class Data
    {
        public int RelationshipSchemaVersion { get; set; }
        public Dictionary<string, int> AffectionByAncient { get; set; } = [];
        public Dictionary<string, bool> MarriedByAncient { get; set; } = [];
        public Dictionary<string, int> MarriageDepthByAncient { get; set; } = [];
        public Dictionary<string, int> MaxAffectionByAncient { get; set; } = [];
        public Dictionary<string, int> AffectionByCharacterAncient { get; set; } = [];
        public Dictionary<string, bool> MarriedByCharacterAncient { get; set; } = [];
        public Dictionary<string, int> MarriageDepthByCharacterAncient { get; set; } = [];
        public Dictionary<string, int> MaxAffectionByCharacterAncient { get; set; } = [];
        public Dictionary<string, int> StoryStageByCharacterAncient { get; set; } = [];
        public HashSet<string> SeenStoryScenes { get; set; } = [];
        public int BirthdayMonth { get; set; }
        public int BirthdayDay { get; set; }
        public int MerchantAffection { get; set; }
        public HashSet<string> MerchantFavorAttemptKeys { get; set; } = [];
        public Dictionary<string, int> MerchantFavorPaidGoldAfterByAttempt { get; set; } = [];
        public Dictionary<string, string> MerchantFavorResultByAttempt { get; set; } = [];
        public HashSet<string> MerchantBargainUsedRunKeys { get; set; } = [];
        public Dictionary<string, int> MerchantBargainPriceByEntry { get; set; } = [];
        public Dictionary<string, bool> AscensionRewardRelicEnabledByKey { get; set; } = [];
        public Dictionary<string, int> GiftCountByAncient { get; set; } = [];
        public bool AffectionRelicUpgradesEnabled { get; set; } = true;
        public bool RedChoicesDisabled { get; set; }
        public bool SpeechBubblesEnabled { get; set; } = true;
        public bool WaifuIntegrationEnabled { get; set; } = true;
        public bool WaifuTouchAffectionEnabled { get; set; } = true;
        public int? NeowAscensionChancePercent { get; set; }
        public int? NeowAidTriggerChancePercent { get; set; }
        public int? AscensionEnemyHpIncreasePercent { get; set; }
        public int? AscensionEnemyDamageIncreasePercent { get; set; }
        public bool AscensionEnemyBuffEffectsEnabled { get; set; } = true;
        public bool HellModeEnabled { get; set; }
    }

    public readonly record struct AffectionChange(int PreviousValue, int Value, int Delta);
    public readonly record struct Birthday(int Month, int Day);
}
