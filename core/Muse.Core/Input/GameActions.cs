namespace Muse.Core.Input;

/// <summary>Names of every input action in the game. Use these, never raw strings.</summary>
public static class GameActions
{
    public const string MoveForward = "move_forward";
    public const string MoveBack = "move_back";
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string LookUp = "look_up";
    public const string LookDown = "look_down";
    public const string LookLeft = "look_left";
    public const string LookRight = "look_right";
    public const string Sprint = "sprint";
    public const string Crouch = "crouch";        // crouch while sprinting = slide
    public const string Aim = "aim";
    public const string Fire = "fire";
    public const string Reload = "reload";
    public const string Interact = "interact";
    public const string Cover = "cover";
    public const string SwapShoulder = "swap_shoulder";
    public const string NextWeapon = "next_weapon";
    public const string VipFollow = "vip_follow";
    public const string VipHold = "vip_hold";
    public const string VipGetDown = "vip_get_down";
    public const string Pause = "pause";
    public const string DebugMenu = "debug_menu";

    // Menu navigation (also used by the debug menu).
    public const string UiAccept = "ui_accept";
    public const string UiCancel = "ui_cancel";
}
