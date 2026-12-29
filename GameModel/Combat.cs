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
    // Ten degrees either side of the nose.
    public const float WeaponBowArcDegrees = 20f;
    public const int DefaultHitChance = 80;
    const float WeaponBowHalfArc = WeaponBowArcDegrees * 0.5f * MathF.PI / 180f;
    const float MissLateral = 48f;
    const float MissPast = 40f;

    public enum OrderKind { None, Move, Attack }
    enum ShotQuarter { Front, Rear, Port, Starboard }

    public Ship Vessel;
    public Pilot Pilot;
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
    public const float HitFlashSeconds = 0.3f;
    public float HitFlash;
    public List<WeaponTrace> Traces = new();
    public List<DamageFloat> DamageFloats = new();
    public ShipComponent LastComponentHit;
    public Dictionary<ShipWeapon, float> Cooldowns = new();
    public float GunCooldown;
    public const float StatusSeconds = 6f;
    public const int MarkHitBonus = 20;
    public const int IonAccuracyPenalty = 10;
    public const int MaxIonStacks = 5;
    public const int EvasionPercentPerPoint = 5;
    public const int MaxEvasionPercent = 35;
    public const int MinEvasionPercent = -25;
    public float MarkRemaining;
    public int IncomingBonusDamage;
    public int ShieldModifier;
    public int EvasionModifier;
    readonly float[] _ionStacks = new float[MaxIonStacks];

    public Vector2 Velocity => new Vector2(MathF.Cos(Heading), MathF.Sin(Heading)) * Speed;
    public Rectangle Hitbox => new Rectangle((int)(Position.X - 16f), (int)(Position.Y - 16f), 32, 32);

    float TurnRate => MathF.Max(0f, Vessel.TurnSpeed) * (MathF.PI / 180f);
    float Accel => MathF.Max(0f, Vessel.Acceleration);
    float MaxSpeed => MathF.Max(0f, Vessel.MaxVelocity);

    public void MatchVesselSpeed()
    {
        if (Vessel == null)
            return;
        float max = Vessel.MaxVelocity;
        if (max < 0f)
            max = 0f;
        if (Speed > max)
            Speed = max;
    }

    public static Combatant FromPlayer(PlayerUnit unit, Vector2 position, float heading)
    {
        Combatant combatant = new Combatant
        {
            Vessel = unit.Vessel,
            Pilot = unit.Pilot,
            Callsign = unit.Pilot != null ? unit.Pilot.PilotCallsign : "Pilot",
            IsPlayer = true,
            Allegiance = -1,
            Position = position,
            Heading = heading
        };
        combatant.ApplyCarriedDamage();
        return combatant;
    }

    public static Combatant FromNpc(NpcUnit unit, Vector2 position, float heading)
    {
        Combatant combatant = new Combatant
        {
            Vessel = unit.Vessel,
            Callsign = unit.Pilot != null ? unit.Pilot.Callsign : "Unknown",
            IsPlayer = false,
            Npc = unit.Pilot,
            Allegiance = unit.Pilot != null ? unit.Pilot.Allegiance : NpcPilot.ALLEGIANCE_HOSTILE,
            Position = position,
            Heading = heading
        };
        combatant.ApplyCarriedDamage();
        return combatant;
    }

    public void IssueMove(Vector2 point)
    {
        if (!InFight)
            return;
        Order = OrderKind.Move;
        MovePoint = point;
        AttackTarget = null;
        Orbiting = false;
    }

    public void IssueAttack(Combatant target)
    {
        if (!InFight || target == null || !target.InFight)
            return;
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
        {
            Brake(dt);
            Translate(dt);
            return;
        }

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

    public void UpdateWeapons(float dt, Random random)
    {
        for (int i = 0; i < Traces.Count;)
        {
            Traces[i].Remaining -= dt;
            if (Traces[i].Remaining <= 0f)
                Traces.RemoveAt(i);
            else
                i++;
        }

        if (HitFlash > 0f)
            HitFlash -= dt;
        TickStatus(dt);
        for (int n = 0; n < DamageFloats.Count;)
        {
            DamageFloat floater = DamageFloats[n];
            floater.Remaining -= dt;
            floater.Position.Y -= 48f * dt;
            if (floater.Remaining <= 0f)
                DamageFloats.RemoveAt(n);
            else
                n++;
        }

        if (!InFight || Vessel == null || Vessel.components == null || random == null)
            return;

        if (GunCooldown > 0f)
        {
            GunCooldown -= dt;
            if (GunCooldown < 0f)
                GunCooldown = 0f;
        }

        bool canAim = false;
        float distance = 0f;
        Vector2 toTarget = Vector2.Zero;
        if (AttackTarget != null && AttackTarget != this && AttackTarget.InFight)
        {
            toTarget = AttackTarget.Position - Position;
            distance = toTarget.Length();
            if (distance >= 1f)
            {
                float aim = MathF.Atan2(toTarget.Y, toTarget.X);
                canAim = MathF.Abs(WrapAngle(aim - Heading)) <= WeaponBowHalfArc;
            }
        }

        // One gun per shot. The ship's guns then wait out that weapon's cooldown.
        if (GunCooldown > 0f || !canAim || AttackTarget == null || !AttackTarget.InFight)
            return;

        ShipWeapon best = null;
        List<ShipComponent> parts = Vessel.components;
        for (int c = 0; c < parts.Count; c++)
        {
            if (parts[c] == null || parts[c].Destroyed)
                continue;
            List<ShipWeapon> mounted = parts[c].Weapons;
            if (mounted == null)
                continue;
            for (int w = 0; w < mounted.Count; w++)
            {
                ShipWeapon weapon = mounted[w];
                if (weapon == null || weapon.Destroyed || distance > weapon.Range)
                    continue;
                if (best == null || weapon.Damage > best.Damage)
                    best = weapon;
            }
        }
        if (best == null)
            return;

        FireOne(best, toTarget, distance, random);
        GunCooldown = best.Cooldown < 0f ? 0f : best.Cooldown;
    }

    public void NoteHit(int damage)
    {
        HitFlash = HitFlashSeconds;
        Vector2 origin = Position + new Vector2(20f, -28f);
        origin.Y -= 16f * DamageFloats.Count;
        DamageFloats.Add(new DamageFloat
        {
            Text = (damage < 0 ? 0 : damage).ToString(),
            Position = origin,
            Remaining = DamageFloat.Lifetime
        });
    }

    void FireOne(ShipWeapon weapon, Vector2 toTarget, float distance, Random random)
    {
        bool hit = (random.Next() % 100) + 1 <= HitChanceAgainst(AttackTarget);
        Vector2 end = AttackTarget.Position;
        ShipComponent struck = null;
        int damage = weapon.Damage < 0 ? 0 : weapon.Damage;
        if (hit)
        {
            AttackTarget.IncomingBonusDamage = 0;
            if (weapon.WeaponEffects != null)
            {
                for (int i = 0; i < weapon.WeaponEffects.Count; i++)
                    weapon.WeaponEffects[i]?.Invoke(AttackTarget);
            }
            damage += AttackTarget.IncomingBonusDamage;
            if (damage < 0)
                damage = 0;
            AttackTarget.IncomingBonusDamage = 0;

            // Effects have already landed. The shield then soaks the first points, down to 0.
            damage -= AttackTarget.CurrentShielding();
            if (damage < 0)
                damage = 0;

            struck = StrikeComponent(random);
            if (struck != null)
            {
                AttackTarget.LastComponentHit = struck;
                AttackTarget.ApplyHit(struck, weapon, random, this, damage);
            }
            AttackTarget.NoteHit(damage);
        }
        else
        {
            Vector2 forward = toTarget / distance;
            Vector2 lateral = new Vector2(-forward.Y, forward.X);
            if (random.Next(2) == 0)
                lateral = -lateral;
            end = AttackTarget.Position + lateral * MissLateral + forward * MissPast;
        }

        Traces.Add(new WeaponTrace
        {
            From = Position,
            To = end,
            Remaining = WeaponTrace.Lifetime,
            Hit = hit,
            Component = struck,
            Weapon = weapon
        });
    }

    ShipComponent StrikeComponent(Random random)
    {
        List<ShipComponent> parts = AttackTarget.Vessel?.components;
        if (parts == null || parts.Count == 0)
            return null;
        if (parts.Count <= 3)
            return parts[random.Next(parts.Count)];
        if (parts.Count == 4)
            return PickScout(parts, random);
        if (parts.Count == 5)
            return PickExplorer(parts, random);
        if (parts.Count == 6)
            return PickYacht(parts, random);
        return parts[random.Next(parts.Count)];
    }

    ShipComponent PickYacht(List<ShipComponent> parts, Random random)
    {
        ShotQuarter quarter = QuarterFrom(AttackTarget, Position);
        if (quarter == ShotQuarter.Front)
            return PickWeighted(parts, random, ("Port Bow", 25), ("Starboard Bow", 25), ("Port Wing", 25), ("Starboard Wing", 25));
        if (quarter == ShotQuarter.Rear)
            return PickWeighted(parts, random, ("Stern Hull", 30), ("Main Hull", 30), ("Port Wing", 20), ("Starboard Wing", 20));
        if (quarter == ShotQuarter.Port)
            return PickWeighted(parts, random, ("Port Bow", 25), ("Port Wing", 25), ("Main Hull", 25), ("Stern Hull", 25));
        return PickWeighted(parts, random, ("Starboard Bow", 25), ("Starboard Wing", 25), ("Main Hull", 25), ("Stern Hull", 25));
    }

    ShipComponent PickExplorer(List<ShipComponent> parts, Random random)
    {
        ShotQuarter quarter = QuarterFrom(AttackTarget, Position);
        if (quarter == ShotQuarter.Front)
            return PickWeighted(parts, random, ("Forward Hull", 30), ("Center Hull", 10), ("Port Wing", 30), ("Starboard Wing", 30));
        if (quarter == ShotQuarter.Rear)
            return PickWeighted(parts, random, ("Aft Hull", 30), ("Center Hull", 10), ("Port Wing", 30), ("Starboard Wing", 30));
        if (quarter == ShotQuarter.Port)
            return PickWeighted(parts, random, ("Port Wing", 30), ("Center Hull", 30), ("Forward Hull", 20), ("Aft Hull", 20));
        return PickWeighted(parts, random, ("Starboard Wing", 30), ("Center Hull", 30), ("Forward Hull", 20), ("Aft Hull", 20));
    }

    ShipComponent PickScout(List<ShipComponent> parts, Random random)
    {
        ShotQuarter quarter = QuarterFrom(AttackTarget, Position);
        if (quarter == ShotQuarter.Front)
            return PickWeighted(parts, random, ("Forward Hull", 50), ("Port Wing", 25), ("Starboard Wing", 25));
        if (quarter == ShotQuarter.Rear)
            return PickWeighted(parts, random, ("Aft Hull", 50), ("Port Wing", 25), ("Starboard Wing", 25));
        if (quarter == ShotQuarter.Port)
            return PickWeighted(parts, random, ("Port Wing", 50), ("Forward Hull", 25), ("Aft Hull", 25));
        return PickWeighted(parts, random, ("Starboard Wing", 50), ("Forward Hull", 25), ("Aft Hull", 25));
    }

    static ShipComponent PickWeighted(List<ShipComponent> parts, Random random, params (string Name, int Weight)[] table)
    {
        int total = 0;
        for (int i = 0; i < table.Length; i++)
        {
            if (table[i].Weight > 0 && FindPart(parts, table[i].Name) != null)
                total += table[i].Weight;
        }
        if (total <= 0)
            return parts[random.Next(parts.Count)];

        int roll = random.Next(total);
        for (int i = 0; i < table.Length; i++)
        {
            if (table[i].Weight <= 0)
                continue;
            ShipComponent part = FindPart(parts, table[i].Name);
            if (part == null)
                continue;
            roll -= table[i].Weight;
            if (roll < 0)
                return part;
        }
        return parts[parts.Count - 1];
    }

    static ShipComponent FindPart(List<ShipComponent> parts, string name)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            ShipComponent part = parts[i];
            if (part != null && part.Name == name)
                return part;
        }
        return null;
    }

    public void ApplyMark()
    {
        MarkRemaining = StatusSeconds;
    }

    public void ApplyIon()
    {
        for (int i = 0; i < _ionStacks.Length; i++)
        {
            if (_ionStacks[i] <= 0f)
            {
                _ionStacks[i] = StatusSeconds;
                return;
            }
        }
    }

    public int IonStackCount()
    {
        int count = 0;
        for (int i = 0; i < _ionStacks.Length; i++)
        {
            if (_ionStacks[i] > 0f)
                count++;
        }
        return count;
    }

    // Permanent module bonus, plus in-combat modifiers. Any ion stack removes one point.
    public int CurrentShielding()
    {
        int value = ShieldModifier;
        if (Vessel != null)
            value += Vessel.PermanentShieldingBonus;
        if (IonStackCount() > 0)
            value -= 1;
        if (value < 0)
            value = 0;
        return value;
    }

    public int CurrentEvasion()
    {
        int value = EvasionModifier;
        if (Vessel != null)
            value += Vessel.PermanentEvasionBonus;
        return value;
    }

    // Positive evasion lowers hit chance. The percent is capped on its own,
    // so Mark Target stays a separate bonus.
    public int EvasionHitPenalty()
    {
        int percent = CurrentEvasion() * EvasionPercentPerPoint;
        if (percent > MaxEvasionPercent)
            percent = MaxEvasionPercent;
        if (percent < MinEvasionPercent)
            percent = MinEvasionPercent;
        return percent;
    }

    public int HitChanceAgainst(Combatant target)
    {
        int chance = DefaultHitChance;
        chance -= IonAccuracyPenalty * IonStackCount();
        if (target != null)
            chance -= target.EvasionHitPenalty();
        if (target != null && target.MarkRemaining > 0f)
            chance += MarkHitBonus;
        if (chance < 0)
            chance = 0;
        if (chance > 100)
            chance = 100;
        return chance;
    }

    void TickStatus(float dt)
    {
        if (MarkRemaining > 0f)
        {
            MarkRemaining -= dt;
            if (MarkRemaining < 0f)
                MarkRemaining = 0f;
        }
        for (int i = 0; i < _ionStacks.Length; i++)
        {
            if (_ionStacks[i] <= 0f)
                continue;
            _ionStacks[i] -= dt;
            if (_ionStacks[i] < 0f)
                _ionStacks[i] = 0f;
        }
    }

    // Damage strips armor first. Each point that then reduces structure, on a
    // component that stays intact, has a 50% chance to crit one system there.
    void ApplyHit(ShipComponent part, ShipWeapon weapon, Random random, Combatant attacker, int damage)
    {
        if (!InFight || part == null || part.Destroyed || weapon == null)
            return;
        int incoming = damage < 0 ? 0 : damage;
        int absorbed = part.Armor < incoming ? part.Armor : incoming;
        if (absorbed < 0)
            absorbed = 0;
        part.Armor -= absorbed;
        int structureDamage = incoming - absorbed;
        if (structureDamage <= 0)
            return;
        if (structureDamage >= part.Structure)
        {
            part.Structure = 0;
            DestroyComponent(part, attacker, random);
            return;
        }

        part.Structure -= structureDamage;
        for (int i = 0; i < structureDamage; i++)
        {
            if ((random.Next() % 100) + 1 <= 50)
                CritRandomSystem(part, random, attacker);
        }
    }

    void CritRandomSystem(ShipComponent part, Random random, Combatant attacker)
    {
        int living = 0;
        if (part.Weapons != null)
        {
            for (int i = 0; i < part.Weapons.Count; i++)
            {
                ShipWeapon weapon = part.Weapons[i];
                if (weapon != null && !weapon.Destroyed)
                    living++;
            }
        }
        if (part.Modules != null)
        {
            for (int i = 0; i < part.Modules.Count; i++)
            {
                ShipModule module = part.Modules[i];
                if (module != null && !module.Broken)
                    living++;
            }
        }
        if (living == 0)
            return;

        int pick = random.Next(living);
        if (part.Weapons != null)
        {
            for (int i = 0; i < part.Weapons.Count; i++)
            {
                ShipWeapon weapon = part.Weapons[i];
                if (weapon == null || weapon.Destroyed)
                    continue;
                if (pick == 0)
                {
                    weapon.Crit();
                    return;
                }
                pick--;
            }
        }
        if (part.Modules == null)
            return;
        for (int i = 0; i < part.Modules.Count; i++)
        {
            ShipModule module = part.Modules[i];
            if (module == null || module.Broken)
                continue;
            if (pick == 0)
            {
                module.Crit(this);
                if (module.Broken && !module.Optional)
                    Disable(attacker, random);
                return;
            }
            pick--;
        }
    }

    void DestroyComponent(ShipComponent part, Combatant attacker, Random random)
    {
        if (part == null)
            return;
        part.Structure = 0;
        part.Destroyed = true;
        if (part.Weapons != null)
        {
            for (int i = 0; i < part.Weapons.Count; i++)
                part.Weapons[i]?.Destroy();
        }

        bool requiredModule = false;
        if (part.Modules != null)
        {
            for (int i = 0; i < part.Modules.Count; i++)
            {
                ShipModule module = part.Modules[i];
                if (module == null)
                    continue;
                module.Destroy(this);
                if (!module.Optional)
                    requiredModule = true;
            }
        }
        if (!IsWing(part) || requiredModule)
            Disable(attacker, random);
    }

    void ApplyCarriedDamage()
    {
        if (Vessel?.components == null)
            return;
        List<ShipComponent> parts = Vessel.components;
        for (int i = 0; i < parts.Count; i++)
        {
            ShipComponent part = parts[i];
            if (part == null)
                continue;
            if (part.Destroyed || part.Structure <= 0)
            {
                DestroyComponent(part, null, null);
                continue;
            }
            if (part.Modules == null)
                continue;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                ShipModule module = part.Modules[m];
                if (module != null && module.Broken && !module.Optional)
                    Disable(null, null);
            }
        }
    }

    void Disable(Combatant attacker, Random random)
    {
        if (!InFight)
            return;
        InFight = false;
        Order = OrderKind.None;
        AttackTarget = null;
        Orbiting = false;
        if (attacker == null || random == null || !attacker.IsPlayer || attacker.Pilot == null)
            return;
        if (Allegiance != NpcPilot.ALLEGIANCE_HOSTILE)
            return;
        int experience = ((random.Next() % 100) + 1) + ((random.Next() % 100) + 1) + 100;
        attacker.Pilot.Experience += experience;
    }

    static bool IsWing(ShipComponent part)
    {
        return part.Name != null && part.Name.EndsWith("Wing");
    }

    // Heading 0 faces +X and increases clockwise, because screen Y points down.
    // A positive angle from the target's nose is its starboard side.
    static ShotQuarter QuarterFrom(Combatant target, Vector2 shooter)
    {
        Vector2 fromTarget = shooter - target.Position;
        float incoming = MathF.Atan2(fromTarget.Y, fromTarget.X);
        float relative = WrapAngle(incoming - target.Heading);
        float abs = MathF.Abs(relative);
        if (abs <= MathF.PI * 0.25f)
            return ShotQuarter.Front;
        if (abs >= MathF.PI * 0.75f)
            return ShotQuarter.Rear;
        return relative > 0f ? ShotQuarter.Starboard : ShotQuarter.Port;
    }
}

public class WeaponTrace
{
    public const float Lifetime = 0.2f;

    public Vector2 From;
    public Vector2 To;
    public float Remaining;
    public bool Hit;
    public ShipComponent Component;
    public ShipWeapon Weapon;
}

public class DamageFloat
{
    public const float Lifetime = 0.9f;

    public string Text;
    public Vector2 Position;
    public float Remaining;
}