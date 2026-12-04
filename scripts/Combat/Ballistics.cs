using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>Outcome of one bullet.</summary>
public readonly record struct BulletHit(bool Any, Vector3 Position, Vector3 Normal, HitBox? Box, HitZone? Zone, string Description);

/// <summary>
/// Hitscan bullets: the first wall or body part along the line takes the hit; body parts
/// resolve the organs the bullet passed through and apply the damage (universal death rules).
/// </summary>
public static class Ballistics
{
    /// <summary>Raised for every bullet (for the combat HUD / debug log).</summary>
    public static event Action<string>? Reported;

    private static readonly PhysicsRayQueryParameters3D Ray = new() { CollideWithAreas = true, CollideWithBodies = true };

    public static BulletHit Fire(World3D world, Vector3 from, Vector3 direction, float range, float damage, IEnumerable<Rid>? exclude = null)
    {
        var dir = direction.Normalized();
        Ray.From = from;
        Ray.To = from + dir * range;
        Ray.CollisionMask = 1 | HitBoxRig.HitBoxLayer;
        Ray.Exclude = new Godot.Collections.Array<Rid>(exclude ?? Array.Empty<Rid>());
        var hit = world.DirectSpaceState.IntersectRay(Ray);
        if (hit.Count == 0)
        {
            Reported?.Invoke("miss");
            return new BulletHit(false, from + dir * range, -dir, null, null, "miss");
        }
        var pos = (Vector3)hit["position"];
        var normal = (Vector3)hit["normal"];
        if (hit["collider"].As<GodotObject>() is not HitBox box)
        {
            Reported?.Invoke("wall");
            return new BulletHit(true, pos, normal, null, null, "wall");
        }
        var zone = box.Zone;
        var organs = box.Rig.OrgansHit(pos, dir);
        box.Health.TakeDamage(new Damage(zone, DamageType.Bullet, damage, organs), pos, dir);
        var m = box.Health.Model;
        var text = $"{box.Health.DisplayName} {zone}" + (organs.Count > 0 ? $" ({string.Join(", ", organs.Select(Anatomy.Name))})" : " (flesh)") +
                   $" → {m.State}" + (m.BleedPerSecond > 0 && !m.IsDead ? $", bleeding {m.BleedPerSecond:0.#}/s" : "");
        Reported?.Invoke(text);
        return new BulletHit(true, pos, normal, box, zone, text);
    }

    /// <summary>A random direction within a cone of the given half-angle (degrees) around <paramref name="dir"/>.</summary>
    public static Vector3 Spread(Vector3 dir, float degrees)
    {
        if (degrees <= 0.001f)
            return dir.Normalized();
        dir = dir.Normalized();
        var side = dir.Cross(Mathf.Abs(dir.Y) < 0.99f ? Vector3.Up : Vector3.Right).Normalized();
        // Uniform over the cone's cap area (not clustered in the middle, not ring-shaped).
        var angle = Mathf.DegToRad(degrees) * Mathf.Sqrt(GD.Randf());
        var around = GD.Randf() * Mathf.Tau;
        return dir.Rotated(side, angle).Rotated(dir, around).Normalized();
    }
}
