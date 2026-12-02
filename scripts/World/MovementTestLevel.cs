using System.Linq;
using Godot;
using Muse.Core.Input;
using Muse.InputSystem;
using Muse.Player;

namespace Muse.World;

/// <summary>
/// Grey-box test range for movement and camera: open ground, cover-height
/// blocks, walls, a low tunnel (crouch / standing-room check), ramps and
/// stairs. Built in code so it's easy to change.
/// </summary>
public partial class MovementTestLevel : Node3D
{
    private static readonly Color Ground = new(0.42f, 0.43f, 0.45f);
    private static readonly Color Block = new(0.62f, 0.62f, 0.6f);
    private static readonly Color Accent = new(0.85f, 0.55f, 0.2f);

    public override void _Ready()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 0.85f,
            SsaoEnabled = true,
        };
        AddChild(new WorldEnvironment { Environment = env });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-50, -35, 0),
            ShadowEnabled = true,
            LightEnergy = 0.9f,
        });

        Box(new Vector3(0, -0.5f, 0), new Vector3(120, 1, 120), Ground, grid: true);

        // Cover-height blocks (~1.1 m) and full-height walls (3 m).
        for (var i = 0; i < 5; i++)
            Box(new Vector3(-8 + i * 4, 0.55f, -8), new Vector3(2, 1.1f, 0.6f), Block);
        Box(new Vector3(-12, 1.5f, -16), new Vector3(10, 3, 0.6f), Block);
        Box(new Vector3(6, 1.5f, -14), new Vector3(0.6f, 3, 8), Block);

        // Low tunnel: 1.3 m ceiling, forces crouch/slide.
        Box(new Vector3(14, 0.65f + 1.3f, 0), new Vector3(3, 0.3f, 10), Accent);
        Box(new Vector3(12.35f, 0.9f, 0), new Vector3(0.3f, 1.8f, 10), Block);
        Box(new Vector3(15.65f, 0.9f, 0), new Vector3(0.3f, 1.8f, 10), Block);

        // Ramp and stairs.
        var ramp = Box(new Vector3(-14, 1f, 6), new Vector3(4, 0.3f, 10), Block);
        ramp.RotationDegrees = new Vector3(15, 0, 0);
        for (var i = 0; i < 8; i++)
        {
            var h = (i + 1) * 0.2f;
            Box(new Vector3(-6, h / 2f, 4 + i * 0.35f), new Vector3(3, h, 0.35f), Block);
        }
        Box(new Vector3(-6, 0.8f, 7.8f), new Vector3(3, 1.6f, 2), Block);

        // Long sprint lane markers.
        for (var z = -40; z <= 40; z += 10)
            Box(new Vector3(30, 0.05f, z), new Vector3(0.3f, 0.1f, 0.3f), Accent);

        _player = new PlayerCharacter { Name = "Player", Position = new Vector3(0, 0.1f, 4) };
        AddChild(_player);

        BuildHud();
        _selfTest = OS.GetCmdlineUserArgs().Contains("--self-test");
    }

    // ---- Automated movement check (CI): "-- --self-test" ----
    // Presses real input actions and checks the character responds: run,
    // sprint, slide, then crouch. Prints SELFTEST PASS/FAIL and quits.
    private PlayerCharacter _player = null!;
    private bool _selfTest;
    private float _t;
    private int _step;
    private readonly System.Collections.Generic.List<string> _failures = new();

    public override void _PhysicsProcess(double delta)
    {
        if (!_selfTest)
            return;
        _t += (float)delta;
        var m = _player.Movement;
        switch (_step)
        {
            case 0:
                Input.ActionPress(GameActions.MoveForward);
                _step++; _t = 0;
                break;
            case 1 when _t > 1.0f:
                Check(m.Speed > m.Settings.RunSpeed * 0.9f, $"run speed {m.Speed:0.00}");
                Input.ActionPress(GameActions.Sprint);
                _step++; _t = 0;
                break;
            case 2 when _t > 1.0f:
                Check(m.IsSprinting && m.Speed > m.Settings.SprintSpeed * 0.9f, $"sprint speed {m.Speed:0.00}");
                Input.ActionPress(GameActions.Crouch);
                _step++; _t = 0;
                break;
            case 3 when _t > 0.05f:
                Input.ActionRelease(GameActions.Crouch);
                Check(m.Stance == Muse.Core.Movement.Stance.Sliding, $"slide stance {m.Stance}");
                Input.ActionRelease(GameActions.Sprint);
                _step++; _t = 0;
                break;
            case 4 when _t > 1.5f:
                Check(m.Stance == Muse.Core.Movement.Stance.Crouching, $"crouch after slide {m.Stance}");
                Check(_player.GlobalPosition.Z < -5f, $"moved forward to z={_player.GlobalPosition.Z:0.0}");
                Input.ActionRelease(GameActions.MoveForward);
                GD.Print(_failures.Count == 0 ? "SELFTEST PASS" : "SELFTEST FAIL: " + string.Join("; ", _failures));
                GetTree().Quit(_failures.Count == 0 ? 0 : 1);
                _step++;
                break;
        }
    }

    private void Check(bool ok, string what)
    {
        GD.Print($"[SelfTest] {(ok ? "ok  " : "FAIL")} {what}");
        if (!ok)
            _failures.Add(what);
    }

    private StaticBody3D Box(Vector3 position, Vector3 size, Color color, bool grid = false)
    {
        var body = new StaticBody3D { Position = position, CollisionLayer = 1 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        var material = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f };
        if (grid)
        {
            material.Uv1Triplanar = true;
            material.Uv1Scale = new Vector3(0.5f, 0.5f, 0.5f);
            material.AlbedoTexture = GridTexture();
        }
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        AddChild(body);
        return body;
    }

    private static Texture2D GridTexture()
    {
        var image = Image.CreateEmpty(64, 64, false, Image.Format.Rgb8);
        image.Fill(Colors.White);
        for (var i = 0; i < 64; i++)
        {
            image.SetPixel(i, 0, new Color(0.75f, 0.75f, 0.75f));
            image.SetPixel(0, i, new Color(0.75f, 0.75f, 0.75f));
        }
        return ImageTexture.CreateFromImage(image);
    }

    private void BuildHud()
    {
        var hud = new CanvasLayer { Name = "Hud" };
        AddChild(hud);

        var dot = new ColorRect
        {
            Color = new Color(1, 1, 1, 0.85f),
            Size = new Vector2(4, 4),
            AnchorLeft = 0.5f, AnchorTop = 0.5f, AnchorRight = 0.5f, AnchorBottom = 0.5f,
            OffsetLeft = -2, OffsetTop = -2, OffsetRight = 2, OffsetBottom = 2,
        };
        hud.AddChild(dot);

        var help = new VBoxContainer
        {
            AnchorTop = 1, AnchorBottom = 1,
            OffsetLeft = 20, OffsetTop = -230, OffsetBottom = -20, OffsetRight = 420,
        };
        hud.AddChild(help);
        foreach (var (action, text) in new[]
                 {
                     (GameActions.Sprint, "Sprint"),
                     (GameActions.Crouch, "Crouch  (while sprinting: slide)"),
                     (GameActions.Aim, "Aim"),
                     (GameActions.SwapShoulder, "Swap shoulder"),
                     (GameActions.DebugMenu, "Debug menu (tune movement & camera)"),
                 })
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            row.AddChild(new PromptGlyph { Action = action, GlyphHeight = 30 });
            var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            label.AddThemeConstantOverride("outline_size", 6);
            row.AddChild(label);
            help.AddChild(row);
        }
    }
}
