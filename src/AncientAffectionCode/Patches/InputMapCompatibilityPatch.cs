using Godot;
namespace AncientAffection;

internal static class InputMapCompatibilityPatch
{
    private static readonly MegaCrit.Sts2.Core.Logging.Logger Logger = new(
        MainFile.ModId,
        MegaCrit.Sts2.Core.Logging.LogType.Generic);

    private static readonly (string Missing, string Fallback)[] ControllerAliases =
    [
        ("controller_d_pad_up", "controller_d_pad_north"),
        ("controller_d_pad_down", "controller_d_pad_south"),
        ("controller_d_pad_left", "controller_d_pad_west"),
        ("controller_d_pad_right", "controller_d_pad_east"),
        ("controller_l_stick_press", "controller_joystick_press"),
        ("controller_l_stick_up", "controller_joystick_up"),
        ("controller_l_stick_down", "controller_joystick_down"),
        ("controller_l_stick_left", "controller_joystick_left"),
        ("controller_l_stick_right", "controller_joystick_right"),
        ("controller_r_stick_up", "controller_joystick_up"),
        ("controller_r_stick_down", "controller_joystick_down"),
        ("controller_r_stick_left", "controller_joystick_left"),
        ("controller_r_stick_right", "controller_joystick_right")
    ];

    public static void EnsureControllerActionAliases()
    {
        int added = 0;
        int copiedEvents = 0;

        foreach ((string missingName, string fallbackName) in ControllerAliases)
        {
            var missing = new StringName(missingName);
            if (InputMap.HasAction(missing))
            {
                continue;
            }

            InputMap.AddAction(missing);
            added++;

            var fallback = new StringName(fallbackName);
            if (!InputMap.HasAction(fallback))
            {
                continue;
            }

            foreach (InputEvent inputEvent in InputMap.ActionGetEvents(fallback))
            {
                InputMap.ActionAddEvent(missing, inputEvent);
                copiedEvents++;
            }
        }

        if (added > 0)
        {
            Logger.Info($"[InputMapCompat] registered {added} missing controller action aliases; copiedEvents={copiedEvents}.");
        }
    }
}
