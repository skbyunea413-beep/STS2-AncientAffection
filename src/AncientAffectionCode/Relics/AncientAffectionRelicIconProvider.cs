using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;

namespace AncientAffection;

[HarmonyPatch]
internal static class AncientAffectionRelicIconProvider
{
    private const string HeartIconPath = "res://AncientAffection/images/ui/ancient_affection_heart.webp";

    private static readonly Dictionary<string, Texture2D> Cache = [];

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.Icon), MethodType.Getter)]
    [HarmonyPrefix]
    private static bool IconPrefix(RelicModel __instance, ref Texture2D __result)
    {
        if (__instance is AncientAffectionRelic affectionRelic &&
            Compose(affectionRelic, big: false) is { } composed)
        {
            __result = composed;
            return false;
        }

        return true;
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.BigIcon), MethodType.Getter)]
    [HarmonyPrefix]
    private static bool BigIconPrefix(RelicModel __instance, ref Texture2D __result)
    {
        if (__instance is AncientAffectionRelic affectionRelic &&
            Compose(affectionRelic, big: true) is { } composed)
        {
            __result = composed;
            return false;
        }

        return true;
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.IconOutline), MethodType.Getter)]
    [HarmonyPrefix]
    private static bool IconOutlinePrefix(RelicModel __instance, ref Texture2D __result)
    {
        if (__instance is AncientAffectionRelic affectionRelic)
        {
            Texture2D? outline = ModelDb.GetById<RelicModel>(ModelDb.GetId(affectionRelic.OriginalRelicType)).IconOutline;
            if (outline != null)
            {
                __result = outline;
                return false;
            }
        }

        return true;
    }

    private static Texture2D? Compose(AncientAffectionRelic relic, bool big)
    {
        string key = $"{relic.GetType().FullName}:{big}";
        if (Cache.TryGetValue(key, out Texture2D? cached))
        {
            return cached;
        }

        RelicModel original = ModelDb.GetById<RelicModel>(ModelDb.GetId(relic.OriginalRelicType));
        Texture2D targetTexture = big ? original.BigIcon : original.Icon;
        Texture2D colorSourceTexture = original.BigIcon ?? targetTexture;
        if (targetTexture == null || colorSourceTexture == null)
        {
            return null;
        }

        Vector2I? targetSize = big ? null : new Vector2I(targetTexture.GetWidth(), targetTexture.GetHeight());
        Texture2D composed = ComposeWithHeart(colorSourceTexture, targetSize) ?? targetTexture;
        Cache[key] = composed;
        return composed;
    }

    private static Texture2D? ComposeWithHeart(Texture2D baseTexture, Vector2I? targetSize)
    {
        try
        {
            Image? baseImage = LoadImage(baseTexture);
            Texture2D? heartTexture = ResourceLoader.Load<Texture2D>(HeartIconPath);
            Image? heartImage = heartTexture != null ? LoadImage(heartTexture) : null;
            if (baseImage == null || heartImage == null)
            {
                return null;
            }

            if (targetSize.HasValue && baseImage.GetSize() != targetSize.Value)
            {
                baseImage.Resize(targetSize.Value.X, targetSize.Value.Y, Image.Interpolation.Lanczos);
            }

            Vector2I baseSize = baseImage.GetSize();
            int heartSize = Math.Max(1, Mathf.RoundToInt(Math.Min(baseSize.X, baseSize.Y) * 0.38f));
            heartImage.Resize(heartSize, heartSize, Image.Interpolation.Lanczos);

            int margin = Math.Max(1, Mathf.RoundToInt(Math.Min(baseSize.X, baseSize.Y) * 0.04f));
            var target = new Vector2I(baseSize.X - heartSize - margin, baseSize.Y - heartSize - margin);
            baseImage.BlitRect(heartImage, new Rect2I(Vector2I.Zero, heartImage.GetSize()), target);
            return ImageTexture.CreateFromImage(baseImage);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"AncientAffection: failed to compose relic affection icon: {ex}");
            return null;
        }
    }

    private static Image? LoadImage(Texture2D texture)
    {
        Image? image = texture.GetImage();
        if (image == null)
        {
            GD.PushWarning("AncientAffection: failed to read relic affection icon texture image.");
            return null;
        }

        if (image.GetWidth() <= 0 || image.GetHeight() <= 0)
        {
            GD.PushWarning("AncientAffection: failed to load relic affection icon image.");
            return null;
        }

        if (image.IsCompressed())
        {
            Error error = image.Decompress();
            if (error != Error.Ok)
            {
                GD.PushWarning($"AncientAffection: failed to decompress relic affection icon image: {error}");
                return null;
            }
        }

        image.Convert(Image.Format.Rgba8);
        return image;
    }
}
