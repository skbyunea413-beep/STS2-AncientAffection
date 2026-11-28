using System;
using System.Collections.Generic;
using Godot;

namespace AncientAffection;

/// <summary>
/// Loads the Vakuu boss Spine assets at runtime.
/// The mod's Godot editor has no Spine classes, so the .skel and .atlas files ship as raw files in the PCK
/// (see the export preset's include filter) and the Spine resources are built here through the game's
/// spine-godot extension. The atlas loader resolves the page PNGs through the resource loader, so those are
/// ordinary imported textures.
/// </summary>
internal static class VakuuSpine
{
    private const string Root = "res://AncientAffection/spine";
    private static readonly Dictionary<string, GodotObject> Cache = new();

    /// <summary>Returns a SpineSkeletonDataResource for res://AncientAffection/spine/&lt;name&gt;/&lt;name&gt;.skel, or null.</summary>
    public static GodotObject? LoadSkeletonData(string name, float defaultMix = 0f)
    {
        if (Cache.TryGetValue(name, out GodotObject? cached) && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        try
        {
            string basePath = $"{Root}/{name}/{name}";
            GodotObject? atlas = ClassDB.Instantiate("SpineAtlasResource").AsGodotObject();
            GodotObject? skeleton = ClassDB.Instantiate("SpineSkeletonFileResource").AsGodotObject();
            GodotObject? data = ClassDB.Instantiate("SpineSkeletonDataResource").AsGodotObject();
            if (atlas == null || skeleton == null || data == null)
            {
                GD.PushWarning($"[AncientAffection] Spine classes are not available; cannot load '{name}'.");
                return null;
            }

            Error atlasError = atlas.Call("load_from_atlas_file", basePath + ".atlas").As<Error>();
            Error skeletonError = skeleton.Call("load_from_file", basePath + ".skel").As<Error>();
            if (atlasError != Error.Ok || skeletonError != Error.Ok)
            {
                GD.PushWarning($"[AncientAffection] Failed to read Spine files for '{name}' (atlas: {atlasError}, skeleton: {skeletonError}).");
                return null;
            }

            data.Set("atlas_res", atlas);
            data.Set("skeleton_file_res", skeleton);
            if (defaultMix > 0f)
            {
                data.Set("default_mix", defaultMix);
            }

            if (!data.Call("is_skeleton_data_loaded").AsBool())
            {
                GD.PushWarning($"[AncientAffection] Spine skeleton data for '{name}' did not load.");
                return null;
            }

            Cache[name] = data;
            return data;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[AncientAffection] Exception while loading Spine skeleton '{name}': {exception}");
            return null;
        }
    }

    /// <summary>Creates a SpineSprite node showing the named skeleton, or null if it cannot be loaded.</summary>
    public static Node2D? CreateSprite(string name, float defaultMix = 0f)
    {
        GodotObject? data = LoadSkeletonData(name, defaultMix);
        if (data == null)
        {
            return null;
        }

        if (ClassDB.Instantiate("SpineSprite").AsGodotObject() is not Node2D sprite)
        {
            return null;
        }

        sprite.Call("set_skeleton_data_res", data);
        return sprite;
    }

    /// <summary>Plays an animation on track 0 of a SpineSprite created by <see cref="CreateSprite"/>.</summary>
    public static bool Play(Node2D sprite, string animation, bool loop)
    {
        GodotObject? state = sprite.Call("get_animation_state").AsGodotObject();
        if (state == null)
        {
            return false;
        }

        state.Call("set_animation", animation, loop, 0);
        return true;
    }
}
