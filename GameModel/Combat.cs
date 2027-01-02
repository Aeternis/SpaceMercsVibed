using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using SpaceMercsVibed;

public class CombatEncounter
{
    public const int DEPLOY_MEETING = 0;
    public const int DEPLOY_DEFEND = 1;
    public const int DEPLOY_INTERCEPT = 2;

    public List<NpcUnit> AllNpcs = new();
    public List<PlayerUnit> squadron = new();
    public int Deployment = DEPLOY_MEETING;
    public CombatEncounter(int difficulty, List<PlayerUnit> playerUnits, List<Ship> hostiles, List<Ship> allies, Random random = null, CompanyRecord company = null, int deployment = DEPLOY_MEETING)
    {
        Deployment = deployment;
        foreach(PlayerUnit u in playerUnits)
        {
            squadron.Add(u);
        }
        HashSet<string> used = PilotNames.RosterCallsigns(company);
        foreach(Ship s in hostiles)
        {
            NpcUnit unit = new NpcUnit(s, NpcPilot.ALLEGIANCE_HOSTILE, difficulty, random);
            PilotNames.AssignNpc(unit.Pilot, random, used);
            this.AllNpcs.Add(unit);
        }
        foreach(Ship s in allies)
        {
            NpcUnit unit = new NpcUnit(s, NpcPilot.ALLEGIANCE_ALLIED, difficulty, random);
            PilotNames.AssignNpc(unit.Pilot, random, used);
            this.AllNpcs.Add(unit);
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

    public NpcUnit(Ship s, int allegiance, int difficulty, Random random)
        : this(s, allegiance)
    {
        this.Pilot?.RollPersonality(difficulty, random);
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

    public static readonly int AI_COWARD = 1;
    public static readonly int AI_CAUTIOUS = 2;
    public static readonly int AI_DEEPSTRIKE = 3;
    public static readonly int AI_SUPPORT = 4;
    public static readonly int AI_VETERAN = 5;
    public static readonly int AI_CHASER = 6;

    public static readonly int ALLEGIANCE_HOSTILE = 0;
    public static readonly int ALLEGIANCE_NEUTRAL = 1;
    public static readonly int ALLEGIANCE_ALLIED = 2;
    public string Callsign = "Jimbob";
    public string FirstName = "";
    public string LastName = "";
    public int skillLevel = AI_ROOKIE;

    public int Allegiance = 0;

    public int AiPersonality = 0;

    public NpcPilot(int allegiance)
    {
        this.Allegiance = allegiance;
    }

    // Each point of mission difficulty is one 30% chance at an advanced personality.
    // The first success wins. Otherwise the pilot is Rookie or Coward.
    public void RollPersonality(int difficulty, Random random)
    {
        if (random == null)
            return;

        int[] advanced =
        {
            AI_CAUTIOUS,
            AI_DEEPSTRIKE,
            AI_SUPPORT,
            AI_CHASER
        };
        for (int i = 0; i < difficulty; i++)
        {
            int roll = (random.Next() % 100) + 1;
            if (roll <= 30)
            {
                skillLevel = advanced[random.Next() % advanced.Length];
                AiPersonality = skillLevel;
                return;
            }
        }

        int coin = (random.Next() % 100) + 1;
        skillLevel = coin <= 50 ? AI_ROOKIE : AI_COWARD;
        AiPersonality = skillLevel;
    }

    public static string BehaviorName(int behavior)
    {
        if (behavior == AI_COWARD)
            return "Coward";
        if (behavior == AI_CAUTIOUS)
            return "Cautious";
        if (behavior == AI_DEEPSTRIKE)
            return "Deepstrike";
        if (behavior == AI_SUPPORT)
            return "Support";
        if (behavior == AI_VETERAN)
            return "Veteran";
        if (behavior == AI_CHASER)
            return "Chaser";
        return "Rookie";
    }

    public static bool TryParseBehavior(string name, out int behavior)
    {
        string text = name == null ? "" : name.Trim();
        if (text.Length == 0 || text.Equals("Rookie", StringComparison.OrdinalIgnoreCase))
        {
            behavior = AI_ROOKIE;
            return true;
        }
        if (text.Equals("Coward", StringComparison.OrdinalIgnoreCase))
        {
            behavior = AI_COWARD;
            return true;
        }
        if (text.Equals("Cautious", StringComparison.OrdinalIgnoreCase))
        {
            behavior = AI_CAUTIOUS;
            return true;
        }
        if (text.Equals("Deepstrike", StringComparison.OrdinalIgnoreCase))
        {
            behavior = AI_DEEPSTRIKE;
            return true;
        }
        if (text.Equals("Support", StringComparison.OrdinalIgnoreCase))
        {
            behavior = AI_SUPPORT;
            return true;
        }
        if (text.Equals("Veteran", StringComparison.OrdinalIgnoreCase))
        {
            behavior = AI_VETERAN;
            return true;
        }
        if (text.Equals("Chaser", StringComparison.OrdinalIgnoreCase))
        {
            behavior = AI_CHASER;
            return true;
        }
        behavior = AI_ROOKIE;
        return false;
    }
}

public readonly struct LogRun
{
    public readonly string Text;
    public readonly Color Color;

    public LogRun(string text, Color color)
    {
        Text = text ?? "";
        Color = color;
    }
}

/// <summary>
/// One combat message. Each run is a colored span, recorded when the line is written.
/// </summary>
public sealed class LogLine
{
    public string Text = "";
    public Color[] Colors = Array.Empty<Color>();
    readonly StringBuilder _text = new();
    readonly List<Color> _colors = new();

    public void Add(string text, Color color)
    {
        if (string.IsNullOrEmpty(text))
            return;
        _text.Append(text);
        for (int i = 0; i < text.Length; i++)
            _colors.Add(color);
    }

    public void Yellow(string text)
    {
        Add(text, Color.Yellow);
    }

    public void Finish()
    {
        Text = _text.ToString();
        Colors = _colors.ToArray();
    }
}

/// <summary>
/// Messages for the current fight. CombatScreen clears this when the fight ends.
/// </summary>
public sealed class CombatLog
{
    public readonly List<LogLine> Lines = new();
    public int Revision { get; private set; }

    public void Write(Action<LogLine> compose)
    {
        if (compose == null)
            return;
        LogLine line = new LogLine();
        compose(line);
        line.Finish();
        if (line.Text.Length == 0)
            return;
        Lines.Add(line);
        Revision++;
    }

    public void Clear()
    {
        Lines.Clear();
        Revision++;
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
    // Base bow arc is 20 degrees, ten either side of the nose. Each firing-arc step changes that by 10%.
    public const float WeaponBowArcDegrees = 20f;
    public const float FiringArcStep = 0.10f;
    public const int DefaultHitChance = 80;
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
    // Where this ship was when it last left the fight. Spawn uses the deployment point.
    public Vector2 LastActivePosition;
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
    public float EngineExplosionTimer = -1f;
    public enum ExplosionRequest { None, Component, Ship }
    public ExplosionRequest PendingExplosion;
    public bool PilotKilled;
    public bool PilotDied;
    public bool PilotFateKnown;
    public bool EjectWhenDisabled;
    public CombatLog Log;
    string _disableName = "";
    Color _disableNameColor = Color.Yellow;
    string _disableTail = "";
    bool _disableLogged;
    public int Behavior = NpcPilot.AI_ROOKIE;
    public float RetreatTimer;
    public Combatant RetreatFrom;
    // A player coward stores orders during this window and flies them once it ends.
    public const float CowardOrderLockSeconds = 2f;
    public float FleeOrderLock;
    bool _fleeOrderWaiting;
    public float StickTargetTimer;
    // Sensors or comms loss. The ship is out of the fight, still on the field, and running for the edge.
    public const float WithdrawJinkSeconds = 3f;
    public const float WithdrawOffscreenSeconds = 2f;
    public bool Withdrawing { get; private set; }
    public bool WithdrawEscaped { get; private set; }
    public bool Surrendered { get; private set; }
    public bool Captured { get; private set; }
    public float WithdrawBlink { get; private set; }
    float _withdrawJinkLeft;
    float _withdrawCourseTimer;
    float _withdrawDesiredHeading;
    float _withdrawDesiredSpeed;
    float _withdrawOffscreen;
    Vector2 _withdrawExit;
    bool _withdrawExitChosen;
    bool _withdrawStarted;

    public bool CanBeShot => (InFight || Withdrawing) && !WithdrawEscaped && !Surrendered;

    // Stops the edge run. The first call reports the change so the screen can settle the ship once.
    public bool Surrender()
    {
        if (Surrendered)
            return false;
        Surrendered = true;
        WithdrawEscaped = false;
        Speed = 0f;
        Order = OrderKind.None;
        AttackTarget = null;
        Orbiting = false;
        if (Log != null)
        {
            Log.Write(line =>
            {
                AppendName(line, this);
                line.Yellow(" surrendered.");
            });
        }
        return true;
    }

    public void MarkCaptured()
    {
        if (Captured || PilotDied)
            return;
        Captured = true;
        if (Log == null || !PilotFateKnown)
            return;
        Log.Write(line =>
        {
            AppendName(line, this);
            line.Yellow(" [CAPTURED].");
        });
    }

    public bool ConsumeWithdrawStart()
    {
        if (!_withdrawStarted)
            return false;
        _withdrawStarted = false;
        return true;
    }
    public string BehaviorCaption = "";
    public float BehaviorCaptionTimer;
    public const float BehaviorCaptionSeconds = 1.6f;
    bool _cockpitFateRolled;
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
        combatant.Behavior = unit.Pilot != null ? unit.Pilot.DefaultBehavior : NpcPilot.AI_ROOKIE;
        combatant.LastActivePosition = position;
        combatant.ApplyCarriedDamage();
        if (combatant.InFight)
            combatant.IssueMove(position);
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
        combatant.Behavior = unit.Pilot != null ? unit.Pilot.skillLevel : NpcPilot.AI_ROOKIE;
        combatant.LastActivePosition = position;
        combatant.ApplyCarriedDamage();
        return combatant;
    }

    public void ShowBehaviorCaption()
    {
        BehaviorCaption = NpcPilot.BehaviorName(Behavior);
        BehaviorCaptionTimer = BehaviorCaptionSeconds;
    }

    public void TickBehaviorCaption(float dt)
    {
        if (BehaviorCaptionTimer <= 0f)
            return;
        BehaviorCaptionTimer -= dt;
        if (BehaviorCaptionTimer < 0f)
            BehaviorCaptionTimer = 0f;
    }

    public void IssueMove(Vector2 point, bool playerOrder = false)
    {
        if (!InFight)
            return;
        Order = OrderKind.Move;
        MovePoint = point;
        AttackTarget = null;
        Orbiting = false;
        if (IsPlayer && FleeOrderLock > 0f)
            _fleeOrderWaiting = true;
        if (playerOrder)
            LogPlayerOrder("ordered to move.");
    }

    public void IssueAttack(Combatant target, bool playerOrder = false)
    {
        if (!InFight || target == null || !target.CanBeShot)
            return;
        Order = OrderKind.Attack;
        AttackTarget = target;
        LeadReady = false;
        LeadTimer = 0f;
        HasLastVelocity = false;
        Orbiting = false;
        if (IsPlayer && FleeOrderLock > 0f)
            _fleeOrderWaiting = true;
        if (playerOrder)
            LogAttackOrder(target);
    }

    // Advance calls this every frame the ship is off the view. Log only when the point changes.
    public void OrderBackToCenter(Vector2 center)
    {
        if (!InFight)
            return;
        bool same = Order == OrderKind.Move && MovePoint == center;
        IssueMove(center);
        if (!same)
            LogPlayerOrder("ordered back to the center.");
    }

    public void AttachLog(CombatLog log)
    {
        Log = log;
        // Damage already on the hull is applied before the log exists, so component
        // lines from that pass are skipped. A disable from it is still recorded.
        WriteDisableLog();
    }

    public string LogName()
    {
        string call = string.IsNullOrEmpty(Callsign) ? "Unknown" : Callsign;
        string id = Vessel != null ? Vessel.Identifier : null;
        if (string.IsNullOrEmpty(id))
            return call;
        return call + " (" + id + ")";
    }

    void LogPlayerOrder(string action)
    {
        if (!IsPlayer || Log == null)
            return;
        Log.Write(line =>
        {
            AppendName(line, this);
            line.Yellow(" " + action);
        });
    }

    void LogAttackOrder(Combatant target)
    {
        if (!IsPlayer || Log == null || target == null)
            return;
        Log.Write(line =>
        {
            AppendName(line, this);
            line.Yellow(" ordered to attack ");
            AppendName(line, target);
            line.Yellow(".");
        });
    }

    static string LabelOf(string name, string fallback)
    {
        return string.IsNullOrEmpty(name) ? fallback : name;
    }

    static void AppendName(LogLine line, Combatant who)
    {
        if (who == null)
        {
            line.Yellow("target");
            return;
        }
        Color color = NameColor(who);
        line.Add(string.IsNullOrEmpty(who.Callsign) ? "Unknown" : who.Callsign, color);
        string id = who.Vessel != null ? who.Vessel.Identifier : null;
        if (string.IsNullOrEmpty(id))
            return;
        line.Yellow(" (");
        line.Add(id, color);
        line.Yellow(")");
    }

    static Color NameColor(Combatant who)
    {
        if (who.IsPlayer)
            return Color.White;
        if (who.Allegiance == NpcPilot.ALLEGIANCE_ALLIED)
            return Color.LimeGreen;
        if (who.Allegiance == NpcPilot.ALLEGIANCE_NEUTRAL)
            return Color.CornflowerBlue;
        return Color.Red;
    }

    static Color WeaponFill(ShipWeapon weapon)
    {
        if (weapon == null)
            return Color.Yellow;
        ShipSchematicView.SystemColors(weapon, null, out Color fill, out _, out _);
        return fill;
    }

    static Color ModuleFill(ShipModule module)
    {
        if (module == null)
            return Color.Yellow;
        ShipSchematicView.SystemColors(null, module, out Color fill, out _, out _);
        return fill;
    }

    void LogAttack(ShipWeapon weapon, int chance, int roll, bool hit, ShipComponent struck, int armor, int structure)
    {
        if (Log == null)
            return;
        Log.Write(line =>
        {
            AppendName(line, this);
            line.Yellow(" fires ");
            line.Add(LabelOf(weapon != null ? weapon.Name : null, "weapon"), WeaponFill(weapon));
            line.Yellow(" at ");
            AppendName(line, AttackTarget);
            line.Yellow(": " + chance + "% to hit, rolled " + roll + ", ");
            if (!hit)
                line.Yellow("miss.");
            else if (struck == null)
                line.Yellow("hit, but no component was struck.");
            else
            {
                line.Yellow("hit " + LabelOf(struck.Name, "component") + " for ");
                line.Add(armor.ToString(), ShipSchematicView.ArmorPip);
                line.Yellow(" armor and ");
                line.Add(structure.ToString(), ShipSchematicView.StructurePip);
                line.Yellow(" structure.");
            }
        });
    }

    void WriteDisableLog()
    {
        if (_disableLogged || Log == null || InFight || !PilotFateKnown)
            return;
        _disableLogged = true;
        Log.Write(line =>
        {
            AppendName(line, this);
            line.Yellow(" disabled: ");
            line.Add(_disableName, _disableNameColor);
            line.Yellow(_disableTail + ".");
        });
        string fate = PilotFateLabel();
        if (!string.IsNullOrEmpty(fate))
        {
            Log.Write(line =>
            {
                AppendName(line, this);
                line.Yellow(" " + fate + ".");
            });
        }
    }

    public void LogModuleCrit(ShipModule module)
    {
        if (module == null)
            return;
        LogCrit("module", module.Name, ModuleFill(module), module.InstalledLocation, module.CriticalHits + "/" + module.CritPips);
    }

    public void LogWeaponCrit(ShipWeapon weapon)
    {
        if (weapon == null)
            return;
        LogCrit("weapon", weapon.Name, WeaponFill(weapon), weapon.InstalledLocation, weapon.CriticalHits + "/" + weapon.SizeClass);
    }

    void LogCrit(string kind, string name, Color nameColor, ShipComponent part, string hits)
    {
        if (Log == null)
            return;
        Log.Write(line =>
        {
            line.Yellow("Critical hit on ");
            line.Add(LabelOf(name, kind), nameColor);
            line.Yellow(" (" + LabelOf(part != null ? part.Name : null, "component") + ", ");
            AppendName(line, this);
            line.Yellow("): " + hits + ".");
        });
    }

    void LogDestroyed(string kind, string name, Color nameColor)
    {
        if (Log == null)
            return;
        Log.Write(line =>
        {
            line.Add(LabelOf(name, kind), nameColor);
            line.Yellow(" on ");
            AppendName(line, this);
            line.Yellow(" destroyed.");
        });
    }

    public void Think(float dt, IReadOnlyList<Combatant> all)
    {
        if (!InFight || IsPlayer || Npc == null)
            return;
        if (Allegiance != NpcPilot.ALLEGIANCE_HOSTILE && Allegiance != NpcPilot.ALLEGIANCE_ALLIED)
            return;
        // Retreat is its own timer. A move order would orbit once it arrived.
        if (RetreatTimer > 0f)
            return;
        // Chaser stays on a living target until that target is gone.
        if (Behavior == NpcPilot.AI_CHASER
            && AttackTarget != null && AttackTarget.InFight && Order == OrderKind.Attack)
            return;
        if (StickTargetTimer > 0f)
        {
            StickTargetTimer -= dt;
            if (StickTargetTimer < 0f)
                StickTargetTimer = 0f;
            if (AttackTarget != null && AttackTarget.InFight && Order == OrderKind.Attack)
                return;
        }

        AiTimer += dt;
        bool needTarget = AttackTarget == null || !AttackTarget.InFight || Order != OrderKind.Attack;
        if (!needTarget && AiTimer < 1f)
            return;
        AiTimer = 0f;

        Combatant pick = PickTarget(all);
        if (pick == null)
        {
            Order = OrderKind.None;
            AttackTarget = null;
            return;
        }
        if (pick != AttackTarget || Order != OrderKind.Attack)
            IssueAttack(pick);
    }

    public void Advance(float dt, Rectangle view, Random random)
    {
        if (Surrendered)
            return;

        if (Withdrawing)
        {
            AdvanceWithdraw(dt, view, random);
            return;
        }

        if (!InFight)
        {
            Brake(dt);
            Translate(dt);
            return;
        }

        if (FleeOrderLock > 0f)
        {
            FleeOrderLock -= dt;
            if (FleeOrderLock < 0f)
                FleeOrderLock = 0f;
        }

        bool holdFlee = RetreatTimer > 0f && !(IsPlayer && _fleeOrderWaiting && FleeOrderLock <= 0f);
        if (holdFlee)
        {
            FlyRetreat(dt);
            RetreatTimer -= dt;
            if (RetreatTimer < 0f)
                RetreatTimer = 0f;
        }
        else if (Order == OrderKind.Attack)
        {
            if (AttackTarget == null || !AttackTarget.CanBeShot)
            {
                if (IsPlayer && AttackTarget != null && !AttackTarget.InFight && !AttackTarget.Withdrawing)
                    IssueMove(AttackTarget.LastActivePosition);
                else
                {
                    Order = OrderKind.None;
                    AttackTarget = null;
                    Orbiting = false;
                }
            }
            else if (Behavior == NpcPilot.AI_CAUTIOUS || Behavior == NpcPilot.AI_SUPPORT)
                FlyRangeBand(dt);
            else if (Behavior == NpcPilot.AI_DEEPSTRIKE)
                FlyDeepstrike(dt);
            else if (Behavior == NpcPilot.AI_CHASER)
                FlyChase(dt);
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

        if (!holdFlee)
        {
            RetreatTimer = 0f;
            _fleeOrderWaiting = false;
        }

        if (IsPlayer && !view.Contains(Position))
            OrderBackToCenter(new Vector2(view.Width * 0.5f, view.Height * 0.5f));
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

    static Vector2 OrbitOffset(float phase, float radiusX = OrbitRadius, float radiusY = OrbitRadius)
    {
        if (phase < 1f)
        {
            float phi = MathF.PI + phase * MathF.PI * 2f;
            return new Vector2(
                radiusX * (1f + MathF.Cos(phi)),
                radiusY * MathF.Sin(phi));
        }

        float psi = -(phase - 1f) * MathF.PI * 2f;
        return new Vector2(
            radiusX * (-1f + MathF.Cos(psi)),
            radiusY * MathF.Sin(psi));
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

    void AdvanceWithdraw(float dt, Rectangle view, Random random)
    {
        WithdrawBlink += dt;
        if (_withdrawJinkLeft > 0f)
        {
            _withdrawJinkLeft -= dt;
            _withdrawCourseTimer -= dt;
            if (_withdrawCourseTimer <= 0f)
            {
                PickWithdrawCourse(random);
                _withdrawCourseTimer = 0.45f + UnitRandom(random) * 0.5f;
            }
            FlyWithdrawCourse(dt);
            if (_withdrawJinkLeft > 0f)
                return;
        }

        if (!_withdrawExitChosen)
        {
            _withdrawExit = RandomEdgePoint(view, random);
            _withdrawExitChosen = true;
        }
        FlyThrough(_withdrawExit, dt);
        if (view.Contains(Position))
        {
            _withdrawOffscreen = 0f;
            return;
        }
        _withdrawOffscreen += dt;
        if (_withdrawOffscreen >= WithdrawOffscreenSeconds)
            WithdrawEscaped = true;
    }

    void PickWithdrawCourse(Random random)
    {
        _withdrawDesiredHeading = UnitRandom(random) * MathF.PI * 2f;
        _withdrawDesiredSpeed = UnitRandom(random) * MaxSpeed;
    }

    void FlyWithdrawCourse(float dt)
    {
        TurnToward(new Vector2(MathF.Cos(_withdrawDesiredHeading), MathF.Sin(_withdrawDesiredHeading)), dt);
        if (Speed > _withdrawDesiredSpeed + 8f)
            Brake(dt);
        else if (Speed < _withdrawDesiredSpeed - 8f)
            Accelerate(dt);
        Translate(dt);
    }

    // Keep the heading once the edge point is close, so the ship crosses it instead of stopping.
    void FlyThrough(Vector2 point, float dt)
    {
        Vector2 to = point - Position;
        if (to.LengthSquared() > 24f * 24f)
            TurnToward(to, dt);
        Accelerate(dt);
        Translate(dt);
    }

    static Vector2 RandomEdgePoint(Rectangle view, Random random)
    {
        int width = view.Width > 1 ? view.Width : 1;
        int height = view.Height > 1 ? view.Height : 1;
        int span = width * 2 + height * 2;
        int pick = random == null ? 0 : random.Next(span);
        if (pick < width)
            return new Vector2(view.Left + pick, view.Top);
        pick -= width;
        if (pick < width)
            return new Vector2(view.Left + pick, view.Bottom - 1);
        pick -= width;
        if (pick < height)
            return new Vector2(view.Left, view.Top + pick);
        pick -= height;
        return new Vector2(view.Right - 1, view.Top + Math.Min(pick, height - 1));
    }

    static float UnitRandom(Random random)
    {
        if (random == null)
            return 0.5f;
        return (float)random.NextDouble();
    }

    void FlyRetreat(float dt)
    {
        Orbiting = false;
        Combatant threat = RetreatFrom != null ? RetreatFrom : AttackTarget;
        Vector2 away = threat != null ? Position - threat.Position : Vector2.Zero;
        if (away.LengthSquared() < 1f)
            away = new Vector2(-MathF.Cos(Heading), -MathF.Sin(Heading));
        away.Normalize();
        FlyToward(Position + away * 520f, dt);
    }

    void FlyRangeBand(float dt)
    {
        Orbiting = false;
        float band = EngageBand();
        Vector2 offset = Position - AttackTarget.Position;
        float dist = offset.Length();
        if (dist < 1f)
            offset = new Vector2(MathF.Cos(Heading), MathF.Sin(Heading));
        else
            offset /= dist;

        if (dist > band + 24f)
            FlyToward(AttackTarget.Position + offset * band, dt);
        else if (dist < band * 0.8f)
            FlyToward(Position + offset * 520f, dt);
        else
        {
            TurnToward(AttackTarget.Position - Position, dt);
            float modest = MaxSpeed * 0.4f;
            if (modest < 16f)
                modest = MathF.Min(MaxSpeed, 16f);
            if (Speed > modest + 8f)
                Brake(dt);
            else if (Speed < modest - 8f)
                Accelerate(dt);
            Translate(dt);
        }
    }

    void FlyChase(float dt)
    {
        Orbiting = false;
        Vector2 forward = new Vector2(MathF.Cos(AttackTarget.Heading), MathF.Sin(AttackTarget.Heading));
        Vector2 slot = AttackTarget.Position - forward * 42f;
        if (Vector2.DistanceSquared(Position, slot) > 28f * 28f)
        {
            FlyToward(slot, dt);
            return;
        }

        // Nose on the target's stern, same heading and speed, so the slot holds.
        TurnToward(AttackTarget.Position - Position, dt);
        float desired = AttackTarget.Speed;
        if (desired > MaxSpeed)
            desired = MaxSpeed;
        if (Speed > desired + 4f)
            Brake(dt);
        else if (Speed < desired - 4f)
            Accelerate(dt);
        Translate(dt);
    }

    void FlyDeepstrike(float dt)
    {
        if (!Orbiting)
            BeginDeepstrike();
        OrbitTime += dt;
        float phase = PositiveMod(OrbitTime / OrbitLobeSeconds, 2f);
        float ahead = PositiveMod(phase + 0.12f, 2f);
        Vector2 slot = AttackTarget.Position + DeepstrikeOffset(phase);
        Vector2 lead = AttackTarget.Position + DeepstrikeOffset(ahead);
        Vector2 aim = Vector2.DistanceSquared(Position, slot) > 64f * 64f
            ? Vector2.Lerp(slot, lead, 0.35f)
            : lead;
        if (Vector2.DistanceSquared(Position, AttackTarget.Position) < 96f * 96f)
            aim = Vector2.Lerp(aim, AttackTarget.Position, 0.55f);

        TurnToward(aim - Position, dt);
        Accelerate(dt);
        Translate(dt);
    }

    void BeginDeepstrike()
    {
        Orbiting = true;
        float best = float.MaxValue;
        float bestPhase = 0f;
        for (int i = 0; i < 48; i++)
        {
            float phase = 2f * i / 48f;
            float distance = Vector2.DistanceSquared(Position, AttackTarget.Position + DeepstrikeOffset(phase));
            if (distance < best)
            {
                best = distance;
                bestPhase = phase;
            }
        }
        OrbitTime = bestPhase * OrbitLobeSeconds;
    }

    // Wider than the rookie eight, and kept off the target's nose. The two lobes
    // meet a short way behind the target, so the inbound leg comes from the stern.
    Vector2 DeepstrikeOffset(float phase)
    {
        const float sideRadius = OrbitRadius * 1.8f;
        const float rearRadius = 56f;
        Vector2 local = OrbitOffset(phase, sideRadius, rearRadius);
        float heading = AttackTarget.Heading;
        Vector2 rear = new Vector2(-MathF.Cos(heading), -MathF.Sin(heading));
        Vector2 side = new Vector2(MathF.Sin(heading), -MathF.Cos(heading));
        return side * local.X + rear * (local.Y + rearRadius);
    }

    Combatant PickTarget(IReadOnlyList<Combatant> all)
    {
        if (Behavior == NpcPilot.AI_DEEPSTRIKE)
        {
            Combatant straggler = PickLongRangeStraggler(all);
            if (straggler != null)
                return straggler;
        }
        else if (Behavior == NpcPilot.AI_CHASER)
            return PickSluggish(all);
        else if (Behavior == NpcPilot.AI_SUPPORT)
            return PickFocused(all);
        return PickClosest(all);
    }

    Combatant PickClosest(IReadOnlyList<Combatant> all)
    {
        Combatant closest = null;
        float best = float.MaxValue;
        for (int i = 0; i < all.Count; i++)
        {
            Combatant other = all[i];
            if (!IsEnemy(other, all))
                continue;
            float distance = Vector2.DistanceSquared(Position, other.Position);
            if (distance < best)
            {
                best = distance;
                closest = other;
            }
        }
        return closest;
    }

    Combatant PickLongRangeStraggler(IReadOnlyList<Combatant> all)
    {
        Combatant bestUnit = null;
        float bestScore = 0f;
        for (int i = 0; i < all.Count; i++)
        {
            Combatant other = all[i];
            if (!IsEnemy(other, all))
                continue;
            float range = LongestWeaponRange(other);
            if (range <= 0f)
                continue;
            float hang = 0f;
            bool foundFriend = false;
            float nearest = float.MaxValue;
            for (int f = 0; f < all.Count; f++)
            {
                Combatant friend = all[f];
                if (friend == null || !friend.InFight || !SameTeam(friend))
                    continue;
                float distance = Vector2.Distance(other.Position, friend.Position);
                if (distance < nearest)
                {
                    nearest = distance;
                    foundFriend = true;
                }
            }
            if (foundFriend)
                hang = nearest;
            float score = range * (1f + hang / 300f);
            if (score > bestScore)
            {
                bestScore = score;
                bestUnit = other;
            }
        }
        return bestUnit;
    }

    Combatant PickSluggish(IReadOnlyList<Combatant> all)
    {
        Combatant bestUnit = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < all.Count; i++)
        {
            Combatant other = all[i];
            if (!IsEnemy(other, all) || other.Vessel == null)
                continue;
            float score = other.Vessel.TurnSpeed
                + other.Vessel.Acceleration * 0.2f
                + Vector2.Distance(Position, other.Position) * 0.05f;
            if (score < bestScore)
            {
                bestScore = score;
                bestUnit = other;
            }
        }
        return bestUnit;
    }

    Combatant PickFocused(IReadOnlyList<Combatant> all)
    {
        Combatant bestUnit = null;
        float bestScore = float.MinValue;
        for (int i = 0; i < all.Count; i++)
        {
            Combatant other = all[i];
            if (!IsEnemy(other, all))
                continue;
            int alliesOn = 0;
            for (int a = 0; a < all.Count; a++)
            {
                Combatant ally = all[a];
                if (ally == null || ally == this || !ally.InFight || !SameTeam(ally))
                    continue;
                if (ally.AttackTarget == other)
                    alliesOn++;
            }
            float score = alliesOn * 10000f - Vector2.Distance(Position, other.Position);
            if (score > bestScore)
            {
                bestScore = score;
                bestUnit = other;
            }
        }
        return bestUnit;
    }

    bool IsEnemy(Combatant other, IReadOnlyList<Combatant> all)
    {
        if (other == null || other == this)
            return false;
        // A ship running from lost sensors or comms is ignored unless it is the last player ship still worth chasing.
        if (other.Withdrawing)
        {
            if (!LastActivePlayer(other, all))
                return false;
        }
        else if (!other.InFight)
            return false;
        if (OnFriendlyTeam(this))
            return other.Allegiance == NpcPilot.ALLEGIANCE_HOSTILE;
        if (Allegiance == NpcPilot.ALLEGIANCE_HOSTILE)
            return OnFriendlyTeam(other);
        return false;
    }

    // True when other is a player ship and no different player ship is still fighting.
    static bool LastActivePlayer(Combatant other, IReadOnlyList<Combatant> all)
    {
        if (other == null || !other.IsPlayer || all == null)
            return false;
        for (int i = 0; i < all.Count; i++)
        {
            Combatant unit = all[i];
            if (unit != null && unit != other && unit.IsPlayer && unit.InFight)
                return false;
        }
        return true;
    }

    bool SameTeam(Combatant other)
    {
        if (other == null)
            return false;
        if (other == this)
            return true;
        if (OnFriendlyTeam(this))
            return OnFriendlyTeam(other);
        return Allegiance == NpcPilot.ALLEGIANCE_HOSTILE
            && other.Allegiance == NpcPilot.ALLEGIANCE_HOSTILE;
    }

    static bool OnFriendlyTeam(Combatant unit)
    {
        return unit.IsPlayer || unit.Allegiance == NpcPilot.ALLEGIANCE_ALLIED;
    }

    static float LongestWeaponRange(Combatant unit)
    {
        float best = 0f;
        List<ShipComponent> parts = unit?.Vessel?.components;
        if (parts == null)
            return best;
        for (int c = 0; c < parts.Count; c++)
        {
            if (parts[c] == null || parts[c].Destroyed || parts[c].Weapons == null)
                continue;
            List<ShipWeapon> mounted = parts[c].Weapons;
            for (int w = 0; w < mounted.Count; w++)
            {
                ShipWeapon weapon = mounted[w];
                if (weapon == null || weapon.Destroyed)
                    continue;
                if (weapon.Range > best)
                    best = weapon.Range;
            }
        }
        return best;
    }

    float EngageBand()
    {
        ShipWeapon weapon = SelectWeapon(0f, false);
        float range = weapon != null && weapon.Range > 0 ? weapon.Range : 48f;
        float band = range * 0.9f;
        if (band < 48f)
            band = 48f;
        return band;
    }

    ShipWeapon SelectWeapon(float distance, bool inRangeOnly)
    {
        bool wantDebuff = Behavior == NpcPilot.AI_SUPPORT;
        bool wantRange = wantDebuff
            || Behavior == NpcPilot.AI_COWARD
            || Behavior == NpcPilot.AI_CAUTIOUS;
        ShipWeapon best = null;
        bool bestDebuff = false;
        List<ShipComponent> parts = Vessel?.components;
        if (parts == null)
            return null;
        for (int c = 0; c < parts.Count; c++)
        {
            if (parts[c] == null || parts[c].Destroyed || parts[c].Weapons == null)
                continue;
            List<ShipWeapon> mounted = parts[c].Weapons;
            for (int w = 0; w < mounted.Count; w++)
            {
                ShipWeapon weapon = mounted[w];
                if (weapon == null || weapon.Destroyed)
                    continue;
                if (inRangeOnly && distance > weapon.Range)
                    continue;
                bool debuff = IsDebuffWeapon(weapon);
                if (best == null)
                {
                    best = weapon;
                    bestDebuff = debuff;
                    continue;
                }
                if (wantDebuff && debuff != bestDebuff)
                {
                    if (debuff)
                    {
                        best = weapon;
                        bestDebuff = true;
                    }
                    continue;
                }
                if (wantRange)
                {
                    if (weapon.Range > best.Range || (weapon.Range == best.Range && weapon.HitDamage() > best.HitDamage()))
                    {
                        best = weapon;
                        bestDebuff = debuff;
                    }
                }
                else if (weapon.HitDamage() > best.HitDamage())
                {
                    best = weapon;
                    bestDebuff = debuff;
                }
            }
        }
        return best;
    }

    static bool IsDebuffWeapon(ShipWeapon weapon)
    {
        if (weapon?.EffectStrings == null)
            return false;
        for (int i = 0; i < weapon.EffectStrings.Count; i++)
        {
            string name = weapon.EffectStrings[i];
            if (name == "Weak Ion" || name == "Standard Ion" || name == "Mark Target")
                return true;
        }
        return false;
    }

    void NoteAttacked(Combatant attacker)
    {
        if (!InFight || attacker == null || attacker == this || !attacker.InFight)
            return;
        if (Behavior == NpcPilot.AI_COWARD)
        {
            bool starting = RetreatTimer <= 0f;
            if (!(IsPlayer && _fleeOrderWaiting))
                IssueAttack(attacker);
            RetreatFrom = attacker;
            RetreatTimer = 3f;
            Orbiting = false;
            if (IsPlayer && starting)
            {
                FleeOrderLock = CowardOrderLockSeconds;
                _fleeOrderWaiting = false;
                LogPlayerOrder("is fleeing.");
            }
            return;
        }
        if (Behavior == NpcPilot.AI_CAUTIOUS || Behavior == NpcPilot.AI_SUPPORT)
        {
            IssueAttack(attacker);
            StickTargetTimer = 4.5f;
            Orbiting = false;
        }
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
        if (AttackTarget != null && AttackTarget != this && AttackTarget.CanBeShot)
        {
            toTarget = AttackTarget.Position - Position;
            distance = toTarget.Length();
            if (distance >= 1f)
            {
                float aim = MathF.Atan2(toTarget.Y, toTarget.X);
                canAim = MathF.Abs(WrapAngle(aim - Heading)) <= FiringHalfArc();
            }
        }

        // One gun per shot. Behavior chooses which gun; the ship then waits out its cooldown.
        if (GunCooldown > 0f || !canAim || AttackTarget == null || !AttackTarget.CanBeShot)
            return;
        if (RetreatTimer > 0f)
            return;
        if ((Behavior == NpcPilot.AI_CAUTIOUS || Behavior == NpcPilot.AI_SUPPORT)
            && distance < EngageBand() * 0.8f)
            return;

        ShipWeapon best = SelectWeapon(distance, true);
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
        int roll = (random.Next() % 100) + 1;
        int chance = HitChanceAgainst(AttackTarget);
        bool hit = roll <= chance;
        Vector2 end = AttackTarget.Position;
        ShipComponent struck = null;
        int damage = weapon.HitDamage();
        int armorDealt = 0;
        int structureDealt = 0;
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
            if (struck != null && !struck.Destroyed && AttackTarget.CanBeShot)
            {
                int incoming = damage < 0 ? 0 : damage;
                armorDealt = struck.Armor < incoming ? struck.Armor : incoming;
                if (armorDealt < 0)
                    armorDealt = 0;
                int leftover = incoming - armorDealt;
                if (leftover < 0)
                    leftover = 0;
                structureDealt = leftover > struck.Structure ? struck.Structure : leftover;
            }
            LogAttack(weapon, chance, roll, true, struck, armorDealt, structureDealt);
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
            LogAttack(weapon, chance, roll, false, null, 0, 0);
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
            return PickLiving(parts, random);
        if (parts.Count == 4)
            return PickScout(parts, random);
        if (parts.Count == 5)
            return PickExplorer(parts, random);
        if (parts.Count == 6)
            return PickYacht(parts, random);
        return PickLiving(parts, random);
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

    // A destroyed component is left out of every angle. The other weights in that
    // angle stay as they are, so the shot lands on whatever is still intact there.
    static ShipComponent PickWeighted(List<ShipComponent> parts, Random random, params (string Name, int Weight)[] table)
    {
        int total = 0;
        bool named = false;
        for (int i = 0; i < table.Length; i++)
        {
            if (table[i].Weight <= 0)
                continue;
            ShipComponent part = FindPart(parts, table[i].Name);
            if (part == null)
                continue;
            named = true;
            if (part.Destroyed)
                continue;
            total += table[i].Weight;
        }
        if (total <= 0)
            return named ? null : PickLiving(parts, random);

        int roll = random.Next(total);
        for (int i = 0; i < table.Length; i++)
        {
            if (table[i].Weight <= 0)
                continue;
            ShipComponent part = FindPart(parts, table[i].Name);
            if (part == null || part.Destroyed)
                continue;
            roll -= table[i].Weight;
            if (roll < 0)
                return part;
        }
        return null;
    }

    static ShipComponent PickLiving(List<ShipComponent> parts, Random random)
    {
        int living = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            ShipComponent part = parts[i];
            if (part != null && !part.Destroyed)
                living++;
        }
        if (living == 0)
            return null;

        int pick = random.Next(living);
        for (int i = 0; i < parts.Count; i++)
        {
            ShipComponent part = parts[i];
            if (part == null || part.Destroyed)
                continue;
            if (pick == 0)
                return part;
            pick--;
        }
        return null;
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

    // Each PermanentFiringArcBonus step widens or narrows the base bow arc by 10%.
    public float FiringHalfArc()
    {
        int steps = Vessel != null ? Vessel.PermanentFiringArcBonus : 0;
        float scale = 1f + FiringArcStep * steps;
        if (scale < 0f)
            scale = 0f;
        return WeaponBowArcDegrees * 0.5f * (MathF.PI / 180f) * scale;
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
        if (!CanBeShot || part == null || part.Destroyed || weapon == null)
            return;
        int incoming = damage < 0 ? 0 : damage;
        int absorbed = part.Armor < incoming ? part.Armor : incoming;
        if (absorbed < 0)
            absorbed = 0;
        part.Armor -= absorbed;
        int structureDamage = incoming - absorbed;
        if (absorbed > 0 || structureDamage > 0)
            NoteAttacked(attacker);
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
                    weapon.Crit(this);
                    if (weapon.Destroyed && !part.Destroyed)
                        LogDestroyed("weapon", weapon.Name, WeaponFill(weapon));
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
                bool wasBroken = module.Broken;
                module.Crit(this);
                // The component explosion already logged this module. A ship
                // explosion also owns the pilot, so the cockpit roll stays out.
                if (!wasBroken && module.Broken && !part.Destroyed)
                    LogDestroyed("module", module.Name, ModuleFill(module));
                if (!wasBroken && module.Broken && module.IsCockpitModule() && PendingExplosion != ExplosionRequest.Ship)
                    NoteCockpitDestroyed(random);
                if (module.Broken && !module.Optional)
                    Disable(attacker, random, module.IsEngineModule(), LabelOf(module.Name, "Module"), ModuleFill(module), " destroyed", IsGuidanceModule(module));
                return;
            }
            pick--;
        }
    }

    public void EquipmentExplosion(ShipModule module, Random random)
    {
        if (module == null)
            return;
        ExplodeMountedPart(module.InstalledLocation, random, module.Name, "Module", "module", ModuleFill(module), module.Broken);
    }

    public void EquipmentExplosion(ShipWeapon weapon, Random random)
    {
        if (weapon == null)
            return;
        ExplodeMountedPart(weapon.InstalledLocation, random, weapon.Name, "Weapon", "weapon", WeaponFill(weapon), weapon.Destroyed);
    }

    void ExplodeMountedPart(ShipComponent part, Random random, string itemName, string labelKind, string logKind, Color itemColor, bool alreadyGone)
    {
        if (part == null || part.Destroyed)
            return;

        bool essential = false;
        if (part.Modules != null)
        {
            for (int i = 0; i < part.Modules.Count; i++)
            {
                ShipModule mounted = part.Modules[i];
                if (mounted != null && !string.IsNullOrEmpty(mounted.EssentialType))
                {
                    essential = true;
                    break;
                }
            }
        }

        if (Log != null)
        {
            Log.Write(line =>
            {
                line.Add(LabelOf(itemName, labelKind), itemColor);
                line.Yellow(" exploded, destroying " + LabelOf(part.Name, "component") + " on ");
                AppendName(line, this);
                line.Yellow(".");
            });
        }
        // Destroy marks the triggering module before OnDestroy runs, so the
        // component pass would otherwise skip its destroyed line.
        if (alreadyGone)
            LogDestroyed(logKind, itemName, itemColor);

        if (essential)
        {
            LastActivePosition = Position;
            InFight = false;
            // Disable and the cockpit roll would resolve the pilot again.
            DestroyComponent(part, null, random, true);
            if (Log != null)
            {
                Log.Write(line =>
                {
                    AppendName(line, this);
                    line.Yellow(" exploded.");
                });
            }
            PendingExplosion = ExplosionRequest.Ship;
            return;
        }

        DestroyComponent(part, null, random);
        if (PendingExplosion != ExplosionRequest.Ship)
            PendingExplosion = ExplosionRequest.Component;
    }

    void DestroyComponent(ShipComponent part, Combatant attacker, Random random, bool suppressShipLoss = false)
    {
        if (part == null)
            return;
        bool fresh = !part.Destroyed;
        part.Structure = 0;
        part.Destroyed = true;
        if (fresh)
            LogDestroyed("component", part.Name, Color.Yellow);
        if (part.Weapons != null)
        {
            for (int i = 0; i < part.Weapons.Count; i++)
            {
                ShipWeapon weapon = part.Weapons[i];
                if (weapon == null)
                    continue;
                bool wasDestroyed = weapon.Destroyed;
                weapon.Destroy();
                if (fresh && !wasDestroyed)
                    LogDestroyed("weapon", weapon.Name, WeaponFill(weapon));
            }
        }

        bool requiredModule = false;
        bool engine = false;
        bool cockpit = false;
        bool guidance = false;
        if (part.Modules != null)
        {
            for (int i = 0; i < part.Modules.Count; i++)
            {
                ShipModule module = part.Modules[i];
                if (module == null)
                    continue;
                bool wasBroken = module.Broken;
                module.Destroy(this);
                if (fresh && !wasBroken)
                    LogDestroyed("module", module.Name, ModuleFill(module));
                if (module.IsEngineModule())
                    engine = true;
                if (!wasBroken && module.IsCockpitModule())
                    cockpit = true;
                if (IsGuidanceModule(module))
                    guidance = true;
                if (!module.Optional)
                    requiredModule = true;
            }
        }
        if (!suppressShipLoss && cockpit)
            NoteCockpitDestroyed(random);
        if (!suppressShipLoss && (!IsWing(part) || requiredModule))
            Disable(attacker, random, engine, LabelOf(part.Name, "Component"), Color.Yellow, " destroyed", guidance && !engine && !cockpit);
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
        }
        if (!InFight && !Withdrawing)
            return;

        ShipModule hard = null;
        ShipModule guidance = null;
        for (int i = 0; i < parts.Count; i++)
        {
            ShipComponent part = parts[i];
            if (part == null || part.Modules == null || part.Destroyed)
                continue;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                ShipModule module = part.Modules[m];
                if (module == null || !module.Broken || module.Optional)
                    continue;
                if (IsGuidanceModule(module))
                {
                    if (guidance == null)
                        guidance = module;
                }
                else if (hard == null)
                    hard = module;
            }
        }
        if (hard != null)
            Disable(null, null, hard.IsEngineModule(), LabelOf(hard.Name, "System"), ModuleFill(hard), " already destroyed", false);
        else if (guidance != null)
            Disable(null, null, false, LabelOf(guidance.Name, "System"), ModuleFill(guidance), " already destroyed", true);
    }

    void NoteCockpitDestroyed(Random random)
    {
        if (_cockpitFateRolled || random == null)
            return;
        _cockpitFateRolled = true;
        int roll = (random.Next() % 100) + 1;
        if (roll > 95)
            return;
        PilotKilled = true;
        PilotDied = true;
        if (!InFight && PilotFateKnown && Log != null)
        {
            string fate = PilotFateLabel();
            if (!string.IsNullOrEmpty(fate))
            {
                Log.Write(line =>
                {
                    AppendName(line, this);
                    line.Yellow(" " + fate + ".");
                });
            }
        }
    }

    public string PilotFateLabel()
    {
        if (InFight || !PilotFateKnown)
            return null;
        if (PilotDied)
            return "[KILLED]";
        if (Captured)
            return "[CAPTURED]";
        if (EjectWhenDisabled)
            return "[EJECTED]";
        return "[SURVIVED]";
    }

    void ArmEngineExplosion(Random random)
    {
        if (EngineExplosionTimer >= 0f || random == null)
            return;
        int roll = (random.Next() % 100) + 1;
        if (roll <= 75)
            EngineExplosionTimer = 1f;
    }

    public bool ConsumePilotKilled()
    {
        if (!PilotKilled)
            return false;
        PilotKilled = false;
        return true;
    }

    public bool TickEngineExplosion(float dt)
    {
        if (EngineExplosionTimer < 0f)
            return false;
        EngineExplosionTimer -= dt;
        if (EngineExplosionTimer > 0f)
            return false;
        EngineExplosionTimer = -1f;
        return true;
    }

    void Disable(Combatant attacker, Random random, bool engineCause, string causeName, Color causeColor, string causeTail, bool withdraw)
    {
        if (PendingExplosion == ExplosionRequest.Ship)
            return;
        if (!InFight && !Withdrawing)
            return;
        // Engine or cockpit loss while running stops the escape and leaves a wreck. No second disable, and no engine blast.
        if (Withdrawing && !withdraw)
        {
            Withdrawing = false;
            _withdrawOffscreen = 0f;
            _withdrawExitChosen = false;
            return;
        }
        if (!InFight)
            return;
        if (!PilotFateKnown)
        {
            EjectWhenDisabled = Vessel != null && Vessel.HasEffectTag("EJECT");
            if (PilotKilled)
                PilotDied = true;
            PilotFateKnown = true;
        }
        _disableName = causeName ?? "";
        _disableNameColor = causeColor;
        _disableTail = causeTail ?? "";
        LastActivePosition = Position;
        InFight = false;
        Order = OrderKind.None;
        AttackTarget = null;
        Orbiting = false;
        RetreatTimer = 0f;
        FleeOrderLock = 0f;
        _fleeOrderWaiting = false;
        StickTargetTimer = 0f;
        if (withdraw)
            BeginWithdraw();
        else if (engineCause)
            ArmEngineExplosion(random);
        WriteDisableLog();
        if (attacker == null || random == null || !attacker.IsPlayer || attacker.Pilot == null)
            return;
        if (Allegiance != NpcPilot.ALLEGIANCE_HOSTILE)
            return;
        int experience = ((random.Next() % 100) + 1) + ((random.Next() % 100) + 1) + 100;
        attacker.Pilot.Experience += experience;
        if (attacker.Pilot.TryUnlockAdvanced(random))
        {
            attacker.Behavior = attacker.Pilot.DefaultBehavior;
            attacker.ShowBehaviorCaption();
        }
    }

    void BeginWithdraw()
    {
        Withdrawing = true;
        WithdrawEscaped = false;
        WithdrawBlink = 0f;
        _withdrawJinkLeft = WithdrawJinkSeconds;
        _withdrawCourseTimer = 0f;
        _withdrawOffscreen = 0f;
        _withdrawExitChosen = false;
        _withdrawStarted = true;
    }

    static bool IsGuidanceModule(ShipModule module)
    {
        if (module == null || module.IsEngineModule() || module.IsCockpitModule())
            return false;
        string kind = module.EssentialType;
        return kind == "Sensors" || kind == "Comms";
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