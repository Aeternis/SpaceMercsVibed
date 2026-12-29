using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SpaceMercsVibed;

public class CombatEncounter
{
    public List<NpcUnit> AllNpcs = new();
    public List<PlayerUnit> squadron = new();
    public CombatEncounter(int difficulty, List<PlayerUnit> playerUnits, List<Ship> hostiles, List<Ship> allies)
    {
        foreach(PlayerUnit u in playerUnits)
        {
            squadron.Add(u);
        }
        foreach(Ship s in hostiles)
        {
            this.AllNpcs.Add(new NpcUnit(s, NpcPilot.ALLEGIANCE_HOSTILE));
        }
        foreach(Ship s in allies)
        {
            this.AllNpcs.Add(new NpcUnit(s, NpcPilot.ALLEGIANCE_ALLIED));
        }
    }
}

public class NpcUnit
{
    public Ship Vessel;
    public NpcPilot Pilot;

    public NpcUnit(Ship s, int allegiance)
    {
        this.Vessel = s;
        this.Pilot = new(allegiance);
    }
}
public class PlayerUnit
{
    public Ship Vessel;
    public Pilot Pilot;

    public PlayerUnit(Ship s, Pilot p)
    {
        this.Vessel = s;
        this.Pilot = p;
    }
}

public class NpcPilot
{
    public static readonly int AI_ROOKIE = 0;
    public static readonly int AI_CAUTIOUS = 1;
    public static readonly int AI_DEEPSTRIKE = 2;
    public static readonly int AI_SUPPORT = 3;
    public static readonly int AI_COWARD = 4;

    public static readonly int ALLEGIANCE_HOSTILE = 0;
    public static readonly int ALLEGIANCE_NEUTRAL = 1;
    public static readonly int ALLEGIANCE_ALLIED = 2;
    public string Callsign = "Jimbob";
    public int skillLevel = AI_ROOKIE;

    public int Allegiance = 0;

    public int AiPersonality = 0;

    public NpcPilot(int allegiance)
    {
        this.Allegiance = allegiance;
    }
}

/// <summary>
/// One ship on the combat field. Velocity is only along the nose: the ship can
/// speed up, slow down, and turn. It cannot strafe.
/// </summary>
public class Combatant
{
    public const float AttackStandoff = 128f;
    // One lobe of the figure-eight. A full pattern is two lobes, so a still
    // target sits in the front arc once per lobe.
    public const float OrbitLobeSeconds = 3f;
    public const float OrbitRadius = 96f;

    public enum OrderKind { None, Move, Attack }

    public Ship Vessel;
    public string Callsign = "";
    public bool IsPlayer;
    public int Allegiance;
    public NpcPilot Npc;

    public Vector2 Position;
    public float Heading;
    public float Speed;
    public bool InFight = true;

    public OrderKind Order = OrderKind.None;
    public Vector2 MovePoint;
    public Combatant AttackTarget;
    public Vector2 Predicted;
    public float LeadTimer;
    public bool LeadReady;
    public Vector2 LastVelocity;
    public bool HasLastVelocity;
    public float AiTimer;
    public bool Orbiting;
    public float OrbitTime;

    public Vector2 Velocity => new Vector2(MathF.Cos(Heading), MathF.Sin(Heading)) * Speed;
    public Rectangle Hitbox => new Rectangle((int)(Position.X - 16f), (int)(Position.Y - 16f), 32, 32);

    float TurnRate => MathF.Max(0f, Vessel.TurnSpeed) * (MathF.PI / 180f);
    float Accel => MathF.Max(0f, Vessel.Acceleration);
    float MaxSpeed => MathF.Max(0f, Vessel.MaxVelocity);

    public static Combatant FromPlayer(PlayerUnit unit, Vector2 position, float heading)
    {
        return new Combatant
        {
            Vessel = unit.Vessel,
            Callsign = unit.Pilot != null ? unit.Pilot.PilotCallsign : "Pilot",
            IsPlayer = true,
            Allegiance = -1,
            Position = position,
            Heading = heading
        };
    }

    public static Combatant FromNpc(NpcUnit unit, Vector2 position, float heading)
    {
        return new Combatant
        {
            Vessel = unit.Vessel,
            Callsign = unit.Pilot != null ? unit.Pilot.Callsign : "Unknown",
            IsPlayer = false,
            Npc = unit.Pilot,
            Allegiance = unit.Pilot != null ? unit.Pilot.Allegiance : NpcPilot.ALLEGIANCE_HOSTILE,
            Position = position,
            Heading = heading
        };
    }

    public void IssueMove(Vector2 point)
    {
        Order = OrderKind.Move;
        MovePoint = point;
        AttackTarget = null;
        Orbiting = false;
    }

    public void IssueAttack(Combatant target)
    {
        Order = OrderKind.Attack;
        AttackTarget = target;
        LeadReady = false;
        LeadTimer = 0f;
        HasLastVelocity = false;
        Orbiting = false;
    }

    public void Think(float dt, IReadOnlyList<Combatant> all)
    {
        if (!InFight || IsPlayer || Npc == null)
            return;
        if (Allegiance != NpcPilot.ALLEGIANCE_HOSTILE)
            return;
        // Skill 0 is the rookie intercept. Higher skills are left for later.
        if (Npc.skillLevel != NpcPilot.AI_ROOKIE)
            return;

        AiTimer += dt;
        bool needTarget = AttackTarget == null || !AttackTarget.InFight || Order != OrderKind.Attack;
        if (!needTarget && AiTimer < 1f)
            return;
        AiTimer = 0f;

        Combatant closest = null;
        float best = float.MaxValue;
        for (int i = 0; i < all.Count; i++)
        {
            Combatant other = all[i];
            if (!other.IsPlayer || !other.InFight)
                continue;
            float distance = Vector2.DistanceSquared(Position, other.Position);
            if (distance < best)
            {
                best = distance;
                closest = other;
            }
        }

        if (closest == null)
        {
            Order = OrderKind.None;
            AttackTarget = null;
            return;
        }
        if (closest != AttackTarget || Order != OrderKind.Attack)
            IssueAttack(closest);
    }

    public void Advance(float dt, Rectangle view)
    {
        if (!InFight)
            return;

        if (Order == OrderKind.Attack)
        {
            if (AttackTarget == null || !AttackTarget.InFight)
            {
                Order = OrderKind.None;
                AttackTarget = null;
            }
            else if (Orbiting || Vector2.Distance(Position, AttackTarget.Position) <= AttackStandoff + 24f)
            {
                if (!Orbiting)
                    BeginOrbit(AttackTarget.Position);
                FlyOrbit(AttackTarget.Position, dt);
            }
            else
            {
                UpdateLead(dt);
                FlyToward(Standoff(), dt);
            }
        }
        else if (Order == OrderKind.Move)
        {
            if (Orbiting || Vector2.Distance(Position, MovePoint) <= 24f)
            {
                if (!Orbiting)
                    BeginOrbit(MovePoint);
                FlyOrbit(MovePoint, dt);
            }
            else
            {
                FlyToward(MovePoint, dt);
            }
        }

        if (IsPlayer && !view.Contains(Position))
            IssueMove(new Vector2(view.Width * 0.5f, view.Height * 0.5f));
    }

    void UpdateLead(float dt)
    {
        LeadTimer += dt;
        if (LeadReady && LeadTimer < 1f)
            return;
        LeadTimer = 0f;
        LeadReady = true;

        Vector2 velocity = AttackTarget.Velocity;
        Vector2 accel = Vector2.Zero;
        if (HasLastVelocity)
            accel = velocity - LastVelocity;
        LastVelocity = velocity;
        HasLastVelocity = true;

        float distance = Vector2.Distance(Position, AttackTarget.Position);
        float leadTime = distance / MathF.Max(MaxSpeed, 1f);
        Predicted = AttackTarget.Position + velocity * leadTime + 0.5f * accel * leadTime * leadTime;
    }

    Vector2 Standoff()
    {
        Vector2 toPredicted = Predicted - Position;
        if (toPredicted.LengthSquared() < 1f)
            toPredicted = new Vector2(MathF.Cos(Heading), MathF.Sin(Heading));
        toPredicted.Normalize();
        return Predicted - toPredicted * AttackStandoff;
    }

    void BeginOrbit(Vector2 anchor)
    {
        Orbiting = true;
        float best = float.MaxValue;
        float bestPhase = 0f;
        for (int i = 0; i < 48; i++)
        {
            float phase = 2f * i / 48f;
            float distance = Vector2.DistanceSquared(Position, anchor + OrbitOffset(phase));
            if (distance < best)
            {
                best = distance;
                bestPhase = phase;
            }
        }
        OrbitTime = bestPhase * OrbitLobeSeconds;
    }

    // Two circles that both pass through the anchor. The right lobe is flown
    // first, then the left, each in OrbitLobeSeconds. The inbound half of a
    // lobe turns the nose onto a motionless anchor.
    void FlyOrbit(Vector2 anchor, float dt)
    {
        OrbitTime += dt;
        float phase = PositiveMod(OrbitTime / OrbitLobeSeconds, 2f);
        float ahead = PositiveMod(phase + 0.12f, 2f);
        Vector2 slot = anchor + OrbitOffset(phase);
        Vector2 lead = anchor + OrbitOffset(ahead);
        Vector2 aim = Vector2.DistanceSquared(Position, slot) > 48f * 48f
            ? Vector2.Lerp(slot, lead, 0.35f)
            : lead;

        TurnToward(aim - Position, dt);
        float desired = MathF.PI * 2f * OrbitRadius / OrbitLobeSeconds;
        float error = MathF.Abs(WrapAngle(MathF.Atan2(aim.Y - Position.Y, aim.X - Position.X) - Heading));
        if (error > MathF.PI / 3f || Speed > desired + 8f)
            Brake(dt);
        else if (Speed < desired - 8f)
            Accelerate(dt);
        Translate(dt);
    }

    static Vector2 OrbitOffset(float phase)
    {
        if (phase < 1f)
        {
            float phi = MathF.PI + phase * MathF.PI * 2f;
            return new Vector2(
                OrbitRadius * (1f + MathF.Cos(phi)),
                OrbitRadius * MathF.Sin(phi));
        }

        float psi = -(phase - 1f) * MathF.PI * 2f;
        return new Vector2(
            OrbitRadius * (-1f + MathF.Cos(psi)),
            OrbitRadius * MathF.Sin(psi));
    }

    static float PositiveMod(float value, float period)
    {
        float wrapped = value % period;
        return wrapped < 0f ? wrapped + period : wrapped;
    }

    void FlyToward(Vector2 point, float dt)
    {
        Vector2 to = point - Position;
        float distance = to.Length();
        if (distance < 8f)
        {
            Brake(dt);
            if (Speed < 4f)
                Speed = 0f;
            else
                Translate(dt);
            return;
        }

        TurnToward(to, dt);
        float error = MathF.Abs(WrapAngle(MathF.Atan2(to.Y, to.X) - Heading));
        float brakeDistance = Accel > 0f
            ? (Speed * Speed) / (2f * Accel)
            : (Speed > 0f ? float.MaxValue : 0f);
        bool brake = distance <= brakeDistance + 10f || error > MathF.PI / 3f;
        if (brake)
            Brake(dt);
        else
            Accelerate(dt);
        Translate(dt);
    }

    void TurnToward(Vector2 direction, float dt)
    {
        if (direction.LengthSquared() < 0.0001f)
            return;
        float desired = MathF.Atan2(direction.Y, direction.X);
        float error = WrapAngle(desired - Heading);
        float maxTurn = TurnRate * dt;
        if (error > maxTurn)
            error = maxTurn;
        else if (error < -maxTurn)
            error = -maxTurn;
        Heading = WrapAngle(Heading + error);
    }

    void Accelerate(float dt)
    {
        Speed = MathF.Min(MaxSpeed, Speed + Accel * dt);
    }

    void Brake(float dt)
    {
        Speed = MathF.Max(0f, Speed - Accel * dt);
    }

    void Translate(float dt)
    {
        Position += new Vector2(MathF.Cos(Heading), MathF.Sin(Heading)) * Speed * dt;
    }

    static float WrapAngle(float radians)
    {
        const float full = MathF.PI * 2f;
        radians = (radians + MathF.PI) % full;
        if (radians < 0f)
            radians += full;
        return radians - MathF.PI;
    }
}