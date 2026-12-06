// Battle stage for BattleDirector: an urban street far off the map (Origin, beyond the camera's far plane from the map)
// where copies of the two fighters face each other down the street, the player's side on the left (BattleDirector). Each volley is
// cut like a firefight: first the shooter alone (front three-quarter, low) firing — muzzle flashes, ejected casings,
// rounds streaking off-screen — then a cut to the unit being shot at, where those rounds land (sparks, dust, the
// hit reaction, damage numbers; a headshot snaps to a close-up on the head). Return fire is the same cut reversed.
// Presentation only: the copies have no scripts or colliders, nothing here reads or draws UnityEngine.Random (the
// combat rolls share that stream; jitter uses a System.Random of its own), and everything runs on unscaled time so
// hit stops don't freeze it.
using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Blindside.Combat;
using Blindside.Map;
using Blindside.Rendering;
using Blindside.UI;

namespace Blindside.Cinematic
{
    public partial class BattleStage : MonoBehaviour
    {
        public static readonly Vector3 Origin = new Vector3(-400f, 0f, 0f);
        const float ActorX = 4f;

        /// <summary>Camera shake impulse (metres) — the director forwards it to BattlefieldCamera.Kick.</summary>
        public Action<float> Kick;
        /// <summary>K.I.A popup at a world point.</summary>
        public Action<Vector3> Kia;
        /// <summary>Headshot UI: unit, label point, head point, damage.</summary>
        public Action<ICombatUnit, Vector3, Vector3, int> Headshot;
        /// <summary>A round lands on screen (hit, miss or blocked): the director drops the HP bar then, not when it was rolled.</summary>
        public Action<ShotEvent> Landed;

        BattleActor leftActor, rightActor;
        readonly System.Random rng = new System.Random(0xB47);
        readonly List<Fx> fx = new List<Fx>();
        readonly List<(float at, Action act)> timeline = new List<(float, Action)>();
        float fov;

        // ================================================================
        //  Camera: which shot is up, on whom, since when (each shot drifts in a little)
        // ================================================================
        enum Shot { Shooter, Target, Head, Face }
        Shot shot;
        BattleActor camActor;
        float shotT0;

        void Cut(Shot s, BattleActor on)
        {
            if (on == null) return;
            shot = s; camActor = on; shotT0 = Time.unscaledTime;
        }

        // across the face's line, toward the street's near side (−z: where the other cuts' cameras stand)
        static Vector3 NearSide(Vector3 faceDir)
        {
            var side = Vector3.Cross(Vector3.up, faceDir);
            return side.z > 0f ? -side : side;
        }

        public CamPose CameraPose()
        {
            var a = camActor ?? leftActor;
            if (a == null) return new CamPose(Origin + new Vector3(0f, 1.2f, -6f), Quaternion.identity, fov);
            float t = Time.unscaledTime - shotT0;
            float s = a.Scale;   // a taller model: every offset grows with it so the framing stays the same
            Vector3 c, look; float f;
            switch (shot)
            {
                case Shot.Shooter:
                {
                    // In front of the shooter, low, off to the street's near side: the muzzle points past the lens.
                    float push = Mathf.Min(t, 1.2f) * .22f;
                    look = a.Torso + new Vector3(a.Dir * .35f * s, .05f * s, 0f);
                    c = a.Home + new Vector3(a.Dir * (1.8f - push) * s, .78f * s, (-1.3f + push * .45f) * s);
                    f = fov + 8f;
                    break;
                }
                case Shot.Face:
                {
                    // the critical round: tight on the shooter's face — in front of where the face really looks (FaceDir), a little
                    // to the street's near side — pushing in while it lines up the shot
                    float push = UIEase.Tactical(Mathf.Clamp01(t / CritLead)) * .25f;
                    var fd = a.FaceDir;
                    look = a.Head + new Vector3(0f, -.02f * s, 0f);
                    c = a.Head + fd * ((1.05f - push) * s) + NearSide(fd) * ((.42f - push * .12f) * s) + Vector3.up * (.04f * s);
                    f = fov - 10f;
                    break;
                }
                case Shot.Head:
                {
                    float push = UIEase.Tactical(Mathf.Clamp01(t / .5f)) * .3f;
                    var fd = a.FaceDir;
                    look = a.Head;
                    c = a.Head + fd * ((1.75f - push) * s) + NearSide(fd) * ((.6f - push * .15f) * s) + Vector3.up * (.06f * s);
                    f = fov - 4f;
                    break;
                }
                default:
                {
                    // From the shooter's side of the street, a little off the line of fire, on the unit being shot at.
                    float push = Mathf.Min(t, 1.5f) * .18f;
                    look = a.Torso + new Vector3(0f, .05f * s, 0f);
                    c = a.Home + new Vector3(a.Dir * (2.5f - push) * s, 1f * s, -1.05f * s);
                    f = fov + 4f;
                    break;
                }
            }
            return new CamPose(c, Quaternion.LookRotation(look - c, Vector3.up), f);
        }

        /// <summary>Builds the stage (inactive) for an engagement between a and b (onRight stands on the right), or returns
        /// null when either has no figure to copy.</summary>
        public static BattleStage TryBuild(ICombatUnit a, ICombatUnit b, ICombatUnit onRight, float fov)
        {
            if (!(a?.View is Component va) || va == null || !(b?.View is Component vb) || vb == null) return null;
            var go = new GameObject("BattleStage");
            go.SetActive(false);
            go.transform.position = Origin;
            var stage = go.AddComponent<BattleStage>();
            stage.fov = fov;
            stage.BuildSet(onRight);
            var right = onRight == b ? b : a;
            var left = right == a ? b : a;
            stage.leftActor = BattleActor.Create(left, go.transform, Origin + new Vector3(-ActorX, 0f, 0f), +1f);
            stage.rightActor = BattleActor.Create(right, go.transform, Origin + new Vector3(ActorX, 0f, 0f), -1f);
            stage.Cut(Shot.Shooter, stage.leftActor);
            return stage;
        }

        /// <summary>Shows the stage, opening on `firstShooter` (the shot the fade reveals).</summary>
        public void Show(ICombatUnit firstShooter)
        {
            Cut(Shot.Shooter, ActorOf(firstShooter) ?? leftActor);
            gameObject.SetActive(true);
        }

        public Vector3? LabelOf(ICombatUnit u)
        {
            var a = ActorOf(u);
            return a != null ? a.Label : (Vector3?)null;
        }

        BattleActor ActorOf(ICombatUnit u)
        {
            if (leftActor != null && leftActor.Unit == u) return leftActor;
            if (rightActor != null && rightActor.Unit == u) return rightActor;
            foreach (var a in supporters) if (a.Unit == u) return a;
            return null;
        }

        /// <summary>`delay` seconds (unscaled) from now, run `act`.</summary>
        public void After(float delay, Action act) => timeline.Add((Time.unscaledTime + delay, act));

        // ================================================================
        //  Volleys: shooter cut → target cut
        // ================================================================
        BattleActor volleyShooter, volleyTarget;
        bool targetUp;                                       // this volley has cut to its target
        readonly List<ShotEvent> pendingImpacts = new List<ShotEvent>();
        float busyUntil;                                     // when the queued cuts/impacts are done

        const float AimBeat = .26f, FewInterval = .17f, BurstInterval = .075f, AfterBurst = .22f;
        /// <summary>How wide a shotgun's pellets fan out round the target's chest (metres, up-down and across).</summary>
        const float PelletSpreadY = .7f, PelletSpreadZ = .9f;
        const float ImpactSeconds = .42f, BurstImpactSeconds = .14f, HeadshotSeconds = .8f, DeathSeconds = 1.25f;

        float ImpactTime(ShotEvent e) => e.Headshot ? (Cine(e) ? (volleyZoomed ? HeadshotSeconds : CritLead + HeadshotSeconds) : ImpactSeconds) : e.Shots >= 4 ? BurstImpactSeconds : ImpactSeconds;

        // ---- a volley known (ShotEvent.CritAt) to land a headshot opens on the shooter's face in close-up — the zoom first, then
        // the rounds (the critical one with its bigger flash), then the target and the head; nothing is fired twice ----
        const float ZoomLead = .5f;
        bool volleyZoomed;

        // ---- a critical round (either side's): the shooter's face in close-up first, then the round, then the head ----
        /// <summary>Whether a unit is the player's (set by the director; kept for presentation choices).</summary>
        public Func<ICombatUnit, bool> IsAlly;
        const float CritLead = .7f, CritFire = .52f;

        static bool CritCut(ShotEvent e) => e.Headshot && e.Hit && !e.ShieldBlocked;

        // the close-ups (the face, the head, the badge) play once a volley: on its first critical round; a later one in the same burst
        // lands as a plain hit with its クリティカル number
        int volleyCritIndex = -1;
        void Claim(ShotEvent e) { if (volleyCritIndex < 0 && CritCut(e)) volleyCritIndex = e.Index; }
        bool Cine(ShotEvent e) => CritCut(e) && e.Index == volleyCritIndex;

        /// <summary>Where a round lands: the volley's first critical one goes through the shooter's face close-up first.</summary>
        void Land(ShotEvent e)
        {
            if (!Cine(e) || volleyZoomed) { Impact(e); return; }   // (a zoomed volley fired its critical round already)
            var s = ActorOf(e.Attacker); var t = ActorOf(e.Target);
            if (s == null || t == null || s.Dead) { Impact(e); return; }
            Cut(Shot.Face, s);
            Blindside.UI.BattleSounds.StageCloseup();   // (the close-up's sound opens with its cut)
            After(CritFire, () => CritRound(s, t, 0));
            After(CritLead, () => Impact(e));
        }

        /// <summary>The critical round leaving the muzzle: a bigger flash, a hot streak, a harder kick.</summary>
        void CritRound(BattleActor s, BattleActor t, int round)
        {
            if (s.Dead) return;
            s.Recoil();
            s.PlayFire();
            Blindside.UI.BattleSounds.StageGun(s.Unit, round);
            Vector3 m = s.Muzzle, dir = new Vector3(s.Dir, 0f, 0f);
            MuzzleFlash.Play(m, dir);
            Blob(m + dir * .08f, new Color32(0xff, 0xc8, 0x1e, 0xff), .34f, .1f);
            Sparks(m + dir * .1f, new Color32(0xff, 0xd2, 0x7a, 0xff), 10, 3.4f);
            Beam(m, t.Head, new Color32(0xff, 0x3b, 0x54, 0xff), .06f, .12f);
            FxBullet.Tracer(m, t.Head);
            Casing(s);
            Kick?.Invoke(.08f);
        }

        /// <summary>One shot of the engagement; returns how long it needs on screen (the director holds the next shot until then).
        /// The first shot of a volley opens on the shooter firing the whole burst, then cuts to the target where the rounds land.</summary>
        public float PlayShot(ShotEvent e)
        {
            var s = ActorOf(e.Attacker); var t = ActorOf(e.Target);
            if (t != null && e.Attacker != leftActor?.Unit && e.Attacker != rightActor?.Unit) return PlaySupport(e, t);   // 支援射撃: not one of the two fighters
            if (s == null || t == null) return 0f;
            float now = Time.unscaledTime;
            if (s != volleyShooter || e.Index == 0)
            {
                if (volleyShooter != null && volleyShooter != s) volleyShooter.Advance(false);
                volleyShooter = s; volleyTarget = t; targetUp = false;
                pendingImpacts.Clear();
                volleyCritIndex = e.CritAt;                  // (known from the first round: the one the close-ups belong to)
                Claim(e);
                int n = Mathf.Max(1, e.Shots);
                // (a gun whose sound is a whole burst fires at that burst's own spacing: the flashes land on its reports)
                float gap = Blindside.UI.BattleSounds.RoundGap(e.Attacker);
                float interval = gap > 0f ? gap : n >= 4 ? BurstInterval : FewInterval;
                volleyZoomed = volleyCritIndex >= 0 && volleyCritIndex < n;
                float lead = 0f;
                if (volleyZoomed)
                {
                    // the zoom first: the shooter's face in close-up, then its cut as it fires
                    Cut(Shot.Face, s);
                    Blindside.UI.BattleSounds.StageCloseup();   // (the close-up's sound opens with its cut)
                    lead = ZoomLead;
                    After(lead, () => { if (volleyShooter == s) { s.Advance(true); Cut(Shot.Shooter, s); } });
                }
                else { s.Advance(true); Cut(Shot.Shooter, s); }
                int crit = volleyZoomed ? volleyCritIndex : -1;
                for (int k = 0; k < n; k++)
                {
                    bool isCrit = k == crit;
                    int round = k;
                    After(lead + AimBeat + k * interval, () => { if (isCrit) CritRound(s, t, round); else MuzzleBurst(s, t, round); });
                }
                float burst = lead + AimBeat + (n - 1) * interval + AfterBurst;
                pendingImpacts.Add(e);
                After(burst, () => { if (volleyShooter == s) { Cut(Shot.Target, t); targetUp = true; FlushImpacts(); } });
                lastLandAt = now + burst + LandOffset(e);
                busyUntil = now + burst + ImpactTime(e);
                HoldForKill(e);
                return busyUntil - now;
            }
            Claim(e);
            if (!targetUp)
            {
                pendingImpacts.Add(e);
                lastLandAt = Mathf.Max(busyUntil, now) + LandOffset(e);   // (it lands once those before it have played: FlushImpacts)
                busyUntil = Mathf.Max(busyUntil, now) + ImpactTime(e);
                HoldForKill(e);
                return busyUntil - now;
            }
            lastLandAt = now + LandOffset(e);
            busyUntil = Mathf.Max(busyUntil, now + ImpactTime(e));
            HoldForKill(e);
            Land(e);
            return busyUntil - now;
        }

        // ---- 支援射撃: an ally joins the fight — it steps in beside the shooter, its face in close-up with the badge, then it fires ----
        /// <summary>The 支援射撃 badge for this unit (set by the director).</summary>
        public Action<ICombatUnit> Support;
        const float SupportFace = .55f, SupportAim = .2f, SupportFly = .32f, SupportForward = .9f, SupportSide = 1.25f, SupportStep = 1.05f;
        readonly List<BattleActor> supporters = new List<BattleActor>(2);

        // beside the fighter who isn't being shot at, a step ahead of it (clear of the cover behind), in a row on the far side of the
        // street: the cuts' cameras stand on the near side of each, so on the near side of the street they would end up inside the buildings
        BattleActor SupporterFor(ICombatUnit u, BattleActor target)
        {
            foreach (var a in supporters) if (a.Unit == u) return a;
            if (!(u?.View is Component c) || c == null) return null;
            var mate = target == rightActor ? leftActor : rightActor;
            float side = SupportSide + supporters.Count * SupportStep;
            var made = BattleActor.Create(u, transform, mate.Home + new Vector3(mate.Dir * SupportForward, 0f, side), mate.Dir);
            supporters.Add(made);
            return made;
        }

        /// <summary>One 支援射撃 round, after whatever is still playing; returns how long it needs on screen.</summary>
        float PlaySupport(ShotEvent e, BattleActor t)
        {
            float now = Time.unscaledTime, wait = Mathf.Max(0f, busyUntil - now);
            volleyCritIndex = -1; volleyZoomed = false; Claim(e);   // (a 支援射撃 round is a volley of its own: face → fire → target already)
            float lead = SupportFace + SupportAim + SupportFly;
            float total = wait + lead + (CritCut(e) ? HeadshotSeconds : ImpactSeconds);
            busyUntil = now + total;
            lastLandAt = now + wait + lead;
            HoldForKill(e);
            total = busyUntil - now;
            After(wait, () =>
            {
                var s = SupporterFor(e.Attacker, t);
                if (s == null) { Impact(e); return; }
                if (volleyShooter != null && volleyShooter != s) volleyShooter.Advance(false);
                volleyShooter = s; volleyTarget = t; targetUp = true;
                pendingImpacts.Clear();
                Cut(Shot.Face, s);
                Support?.Invoke(e.Attacker);
                After(SupportFace, () => { s.Advance(true); Cut(Shot.Shooter, s); });
                After(SupportFace + SupportAim, () => { if (CritCut(e)) CritRound(s, t, 0); else MuzzleBurst(s, t, 0); });
                After(lead, () => { Cut(Shot.Target, t); Impact(e); });
            });
            return total;
        }

        void FlushImpacts()
        {
            float delay = 0f;
            foreach (var e in pendingImpacts)
            {
                var ev = e;
                if (delay <= 0f) Land(ev); else After(delay, () => Land(ev));
                delay += ImpactTime(ev);
            }
            pendingImpacts.Clear();
        }

        // ---- the fall: on the killing round itself (ShotEvent.Kills) — the moment it goes in, the world drops into slow motion and
        // the body goes straight into its fall (no flinch first); a kill with no round on the stage (a blast) falls after what plays ----
        /// <summary>When the last queued round lands (unscaled).</summary>
        float lastLandAt = -1f;
        /// <summary>A round's landing within its slot: the close-up's critical round lands CritLead in; any other at once.</summary>
        float LandOffset(ShotEvent e) => e.Headshot && Cine(e) && !volleyZoomed ? CritLead : 0f;
        public const float FallHitStop = .04f, FallSlow = 1.5f, FallSlowScale = .25f;
        /// <summary>The fall's hit stop and slow motion (seconds of stop, seconds of slow, the slow's time scale): the director's time.</summary>
        public Action<float, float, float> FallTime;
        /// <summary>A body going down on the stage (its K.I.A): the squad radio's kill call waits for it.</summary>
        public static event Action<ICombatUnit> Fell;
        /// <summary>How long a fall holds the stage in real time (the slow motion stretches the clip).</summary>
        static float FallHold => DeathSeconds + FallHitStop + FallSlow * (1f - FallSlowScale);

        /// <summary>`a` goes down now: the fall, the slow motion, its sound, K.I.A.</summary>
        void Fall(BattleActor a)
        {
            if (a == null || a.Dead) return;
            // (a headshot's close-up holds a moment on the hit, then shows the body going)
            if (shot == Shot.Head && camActor == a) After(.28f, () => Cut(Shot.Target, a)); else Cut(Shot.Target, a);
            a.Die();
            FallTime?.Invoke(FallHitStop, FallSlow, FallSlowScale);
            Blindside.UI.BattleSounds.StageFall(a.Unit);
            Kick?.Invoke(.09f);
            Dust(a.Home + new Vector3(-a.Dir * .45f, .05f, 0f), 4, .5f);
            Kia?.Invoke(a.Label);
            Fell?.Invoke(a.Unit);
            busyUntil = Mathf.Max(busyUntil, Time.unscaledTime + FallHold);
        }

        /// <summary>Death of `u` (the kill, reported after the volley); returns how long until it has played out. Fallen already on
        /// its killing round: only the rest of the fall. Otherwise (no round of it on the stage) after what is playing.</summary>
        public float PlayDeath(ICombatUnit u)
        {
            var a = ActorOf(u);
            if (a == null) return 0f;
            float now = Time.unscaledTime;
            if (a.Dead || killPending.Contains(u)) return Mathf.Max(0f, busyUntil - now);
            float start = Mathf.Max(0f, Mathf.Max(busyUntil, lastLandAt) - now) + .02f;
            After(start, () => Fall(a));
            busyUntil = Mathf.Max(busyUntil, now + start + FallHold);
            return busyUntil - now;
        }

        /// <summary>Targets whose killing round is queued (not landed yet): their fall comes with it, not from PlayDeath.</summary>
        readonly HashSet<ICombatUnit> killPending = new HashSet<ICombatUnit>();

        /// <summary>A killing round just queued (landing at lastLandAt): its target falls with it, and the stage holds for the fall.</summary>
        void HoldForKill(ShotEvent e)
        {
            if (!e.Kills || e.Target == null) return;
            killPending.Add(e.Target);
            busyUntil = Mathf.Max(busyUntil, lastLandAt + FallHold);
        }

        // ---- the shooter's cut: muzzle flash, light, casing, a round streaking off toward the target ----
        void MuzzleBurst(BattleActor s, BattleActor t, int round)
        {
            if (s.Dead) return;
            // a shotgun: one blast (the recoil, the flash, the report, the shell on the first pellet) and its pellets fanning out
            bool pellets = CombatSystem.IsShotgun(s.Unit.Weapon);
            Vector3 m = s.Muzzle, dir = new Vector3(s.Dir, 0f, 0f);
            if (!pellets || round == 0)
            {
                s.Recoil();
                s.PlayFire();
                Blindside.UI.BattleSounds.StageGun(s.Unit, round);   // (the report with the flash)
                MuzzleFlash.Play(m, dir);   // particles + its own light, on the gun's muzzle
                Casing(s);
            }
            float sy = pellets ? PelletSpreadY : .2f, sz = pellets ? PelletSpreadZ : .3f;
            var aim = t.Torso + new Vector3(0f, (float)(rng.NextDouble() - .5) * sy, (float)(rng.NextDouble() - .5) * sz);
            Beam(m, aim, new Color32(0xff, 0xf0, 0xb4, 0xff), .03f, .07f);
            FxBullet.Tracer(m, aim);   // the round leaving (the beam, and a particle streak over it)
            Kick?.Invoke(.035f);
        }

        // ---- the target's cut: where each round lands ----
        void Impact(ShotEvent e)
        {
            Landed?.Invoke(e);   // the HP bar drops now, as the round lands
            var s = ActorOf(e.Attacker); var t = ActorOf(e.Target);
            if (s == null || t == null) return;
            Blindside.UI.BattleSounds.StageImpact(e, e.Headshot && Cine(e));   // (the sound as the round lands)
            Vector3 from = s.Muzzle;
            bool kills = e.Kills;
            if (kills) killPending.Remove(e.Target);
            if (e.ShieldBlocked)
            {
                var at = t.Torso + new Vector3(t.Dir * .32f, 0f, 0f);
                Beam(from, at, new Color32(0xff, 0xf0, 0xb4, 0xff), .03f, .08f);
                Sparks(at, Color.white, 12, 3.2f);
                Blob(at, Color.white, .3f, .1f);
                FxBullet.Tracer(from, at);
                FxBullet.Shield(at, at - from);
                t.Flinch(.05f, false);
                t.PlayDodge(true);
                Kick?.Invoke(.04f);
                Popup(t, "BLOCKED", new Color32(0xd8, 0xe2, 0xec, 0xff), 2f);
            }
            else if (!e.Hit)
            {
                // a miss: the round goes wide — past one side of the body (never through it) — and kicks up the street behind
                float side = (float)(rng.NextDouble() - .5) * 2f;
                var at = t.Home + new Vector3(-t.Dir * (2.2f + (float)rng.NextDouble() * 2.5f), .02f + (float)rng.NextDouble() * 1.1f,
                                              Mathf.Sign(side) * (.6f + Mathf.Abs(side) * .6f) * t.Scale);
                Beam(from, at, new Color32(0xff, 0xf0, 0xb4, 0xff), .025f, .08f);
                Dust(at, 3, .35f);
                Chips(at, 5);
                FxBullet.Tracer(from, at);
                FxBullet.Miss(at, at - from);
                Popup(t, "ミス", new Color32(0xb8, 0xc0, 0xca, 0xff), 2.2f);
            }
            else if (e.Headshot && !Cine(e))
            {
                // a critical round after the volley's first: no close-ups again — the hit and its クリティカル number
                var at = t.Head;
                Beam(from, at, new Color32(0xff, 0xf0, 0xb4, 0xff), .035f, .08f);
                Blob(at, Color.white, .28f, .08f);
                Sparks(at, new Color32(0xff, 0xd2, 0x7a, 0xff), 10, 3f);
                FxBullet.Tracer(from, at);
                FxBullet.Hit(at, at - from, true);
                t.Flinch(.16f, true);
                Kick?.Invoke(.07f);
                Popup(t, $"<size=60%>クリティカル</size>\n{e.Damage}", new Color32(0xff, 0xc8, 0x1e, 0xff), 2.6f);
            }
            else if (e.Headshot)
            {
                var at = t.Head;
                Beam(from, at, new Color32(0xff, 0xf0, 0xb4, 0xff), .035f, .08f);
                FxBullet.Tracer(from, at);
                Cut(Shot.Head, t);
                Blob(at, Color.white, .36f, .09f);
                Sparks(at, new Color32(0xff, 0xd2, 0x7a, 0xff), 16, 3.6f);
                Sparks(at, Color.white, 8, 2.4f);
                FxBullet.Hit(at, at - from, true);
                t.Flinch(.22f, true);
                Kick?.Invoke(.1f);
                Popup(t, $"<size=60%>クリティカル</size>\n{e.Damage}", new Color32(0xff, 0xc8, 0x1e, 0xff), 2.8f);
                Headshot?.Invoke(e.Target, t.Label, t.Head, e.Damage);
                After(.62f, () => { if (shot == Shot.Head && camActor == t && !t.Dead) Cut(Shot.Target, t); });
            }
            else
            {
                var at = t.Torso + new Vector3(0f, (float)(rng.NextDouble() - .5) * .18f, (float)(rng.NextDouble() - .5) * .16f);
                Beam(from, at, new Color32(0xff, 0xf0, 0xb4, 0xff), .03f, .07f);
                Blob(at, new Color32(0xff, 0xb1, 0x3b, 0xff), .18f, .08f);
                Sparks(at, new Color32(0xff, 0xc8, 0x6a, 0xff), 9, 2.8f);
                FxBullet.Tracer(from, at);
                FxBullet.Hit(at, at - from, false);
                t.Flinch(.13f, true);
                Kick?.Invoke(.05f);
                Popup(t, e.Damage.ToString(), Color.white, 2.6f);
            }
            // the killing round: the body goes with it — slow motion from the moment it lands
            if (kills) Fall(t);
        }

        void Update()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            for (int i = 0; i < timeline.Count; i++)
            {
                if (timeline[i].at > now) continue;
                var act = timeline[i].act;
                timeline.RemoveAt(i--);
                try { act(); } catch (Exception ex) { Debug.LogException(ex); }
            }
            leftActor?.Tick(now, dt);
            rightActor?.Tick(now, dt);
            foreach (var a in supporters) a.Tick(now, dt);
            var camRot = CameraPose().rotation;
            for (int i = fx.Count - 1; i >= 0; i--)
                if (!fx[i].Tick(now, dt, camRot)) { if (fx[i].go != null) Destroy(fx[i].go); fx.RemoveAt(i); }
        }

        void OnDestroy()
        {
            foreach (var f in fx) { f.Release(); if (f.go != null) Destroy(f.go); }
            leftActor?.DestroyMaterials();
            rightActor?.DestroyMaterials();
            foreach (var a in supporters) a.DestroyMaterials();
            foreach (var m in ownMaterials) if (m != null) Destroy(m);
        }

        // ================================================================
        //  Set: a street between two rows of buildings, the map's own materials (one tile per metre like the map)
        // ================================================================
        readonly List<Material> ownMaterials = new List<Material>();

        // ---- the set follows the map ---------------------------------------------------------------------------------------------
        // (the old one-street-for-every-map set is UI/Legacy/BattleStage.cs.txt)
        // Every surface is dressed in the material the map itself wears for that role (MapWallSync / the map's floor planes: whatever
        // skin the operation gave it), falling back to the stock map materials, then to a plain colour.
        //   indoor (the unit shot at stands under a roof)
        //     timber map (its walls wood or siding)  a house room: the map's floorboards, its wall boards with a baseboard and trimmed
        //         windows (daylight, dusk or night outside), posts, a low ceiling with warm lamps, a door at each end, furniture and
        //         keepsakes along the walls; the fighters' cover is furniture too (BattleStage.Furniture.cs)
        //     any other map  a facility hall: the map's indoor floor with hazard lanes, walls of its commonest wall material between
        //         concrete pillars, pipes, a beamed ceiling with strip lights, crate stacks, a shutter at each end
        //   outdoor  the street between buildings, their fronts in the map's own wall mix, lit windows by the time of day
        struct SetLook
        {
            public bool indoor, night, dusk, crates, woody;
            public int wood, hard, steel;   // how many cells of each wall the map has
            public Material floorIn, floorOut, woodWall, hardWall, steelWall, crate;
            public Material MainWall => steel > wood && steel > hard && steelWall != null ? steelWall : wood > hard ? woodWall : hardWall;
        }

        const string FloorPath = "Blindside_MapRoot/Floor";

        static Material FloorOf(bool indoor)
        {
            var f = GameObject.Find(FloorPath);
            var t = f != null ? f.transform.Find(indoor ? "Floor_Inside" : "Floor_Outside") : null;
            var r = t != null ? t.GetComponent<MeshRenderer>() : null;
            if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
            return FindMapMaterial(indoor ? "Mat_Floor_Inside" : "Mat_Floor_Outside");
        }

        /// <summary>A wall atlas (TutorialStage.AtlasCube: the side face in the lower half, the top plate above).</summary>
        static bool IsAtlas(Material m) => m != null && (m.name.StartsWith(HouseStreetStage.SidingMat, StringComparison.Ordinal)
            || m.name.StartsWith(HouseStreetStage.PlanksMat, StringComparison.Ordinal) || m.name.StartsWith(HouseStreetStage.BrickMat, StringComparison.Ordinal)
            || m.name.StartsWith("M_Wall_Block", StringComparison.Ordinal));

        static SetLook ReadLook(ICombatUnit onRight)
        {
            var look = new SetLook { indoor = IsIndoor(onRight) };
            look.floorIn = FloorOf(true); look.floorOut = FloorOf(false);
            look.woodWall = MapWallSync.MaterialOf(MapWallSync.BlockKind.Wood) ?? FindMapMaterial("Mat_Wall_Wood");
            look.hardWall = MapWallSync.MaterialOf(MapWallSync.BlockKind.Hard) ?? FindMapMaterial("Mat_Hard");
            look.steelWall = FindMapMaterial("ReinforcedSteel") ?? FindMapMaterial("Mat_Wall_Steel");
            look.crate = MapWallSync.MaterialOf(MapWallSync.BlockKind.Crate) ?? FindMapMaterial("Mat_Crate");
            // the street operation skins the wall blocks itself (HouseStreetStage: brick for the solid walls, boards for the breakable ones — on the blocks'
            // renderers, not through MapWallSync): the set takes those
            if (HouseStreetStage.Active)
            {
                look.hardWall = FindMapMaterial(HouseStreetStage.BrickMat) ?? FindMapMaterial(HouseStreetStage.SidingMat) ?? look.hardWall;
                look.woodWall = FindMapMaterial(HouseStreetStage.PlanksMat) ?? look.woodWall;
            }
            var map = MapLibrary.Current;
            if (map == null) return look;
            look.night = map.night; look.dusk = map.dusk && !map.night;
            for (int y = 0; y < map.height; y++)
                for (int x = 0; x < map.width; x++)
                {
                    switch (map.TerrainAt(x, y))
                    {
                        case MapTerrain.Solid: look.hard++; break;
                        case MapTerrain.Breakable: look.wood++; break;
                        case MapTerrain.Reinforced: look.steel++; break;
                    }
                    if (map.crates != null && map.CrateAt(x, y)) look.crates = true;
                }
            // a timber map: its main wall is wood, or the operation skinned its walls in siding / boards
            look.woody = look.wood > look.hard || IsAtlas(look.hardWall) || IsAtlas(look.woodWall);
            return look;
        }

        void BuildSet(ICombatUnit onRight)
        {
            var look = ReadLook(onRight);
            if (!look.indoor) { if (HouseStreetStage.Active) BuildYard(look); else BuildStreet(look); }
            else if (look.woody) BuildHouseRoom(look);
            else BuildHall(look);
            BuildCover(look);
        }

        // A wall face from a map material: an atlas shows only its side half, as one band per metre of height (`shared` is that band's
        // material, tiled (length, .5) by the caller); any other material is one block (`shared` tiled once per metre by the caller).
        void Face(string name, Vector3 centre, Vector3 size, Material shared, bool atlas)
        {
            if (!atlas) { Block(PrimitiveType.Cube, centre, size, shared).name = name; return; }
            int n = Mathf.Max(1, Mathf.RoundToInt(size.y));
            float h = size.y / n, y0 = centre.y - size.y / 2f;
            for (int i = 0; i < n; i++)
                Block(PrimitiveType.Cube, new Vector3(centre.x, y0 + h * (i + .5f), centre.z), new Vector3(size.x, h, size.z), shared).name = name;
        }

        /// <summary>`src` tiled for Face over a face `length` long and `height` high.</summary>
        Material FaceMat(Material src, float length, float height, Color fallback) =>
            Tiled(src, IsAtlas(src) ? new Vector2(length, .5f) : new Vector2(length, height), fallback);

        // ---- indoor, a timber map: a house room ----------------------------------------------------------------------------------
        const float RoomH = 3.3f;

        void BuildHouseRoom(SetLook look)
        {
            var layout = new System.Random(0x53);
            Block(PrimitiveType.Plane, Vector3.zero, new Vector3(4.4f, 1f, 1.6f),
                Tiled(look.floorIn, new Vector2(44f, 16f), new Color(.42f, .3f, .2f))).name = "Floor";
            var wallSrc = look.woodWall ?? look.hardWall;
            bool atlas = IsAtlas(wallSrc);
            var wall = FaceMat(wallSrc, 44f, RoomH, new Color(.55f, .47f, .38f));
            var trim = Flat(new Color(.86f, .84f, .79f), false);
            var baseboard = Flat(new Color(.2f, .14f, .1f), false);
            // what the windows show: daylight, a dusk glow or the night
            var pane = Flat(look.night ? new Color(.05f, .08f, .14f) : look.dusk ? new Color(1f, .62f, .4f) : new Color(.72f, .84f, .95f), !look.night);
            var lamp = Flat(new Color(1f, .86f, .6f), true);
            var bays = new List<Vector3>();   // (the bay's middle, the wall's side, 1 with a window): the furnishings go by them
            for (int side = -1; side <= 1; side += 2)
            {
                float zw = side * (HallHalfZ + .15f);
                Face("RoomWall", new Vector3(0f, RoomH / 2f, zw), new Vector3(44f, RoomH, .3f), wall, atlas);
                Block(PrimitiveType.Cube, new Vector3(0f, .08f, zw - side * .17f), new Vector3(44f, .16f, .05f), baseboard).name = "Baseboard";
                for (float x = -20f; x <= 20f; x += HallBay)
                {
                    Block(PrimitiveType.Cube, new Vector3(x, RoomH / 2f, zw - side * .2f), new Vector3(.22f, RoomH, .12f), trim).name = "Post";
                    float mid = x + HallBay * .5f;
                    if (mid > 21f) continue;
                    // a window with a white frame (some bays plain)
                    bool window = layout.NextDouble() < .7;
                    bays.Add(new Vector3(mid, side, window ? 1f : 0f));
                    if (window)
                    {
                        float zf = zw - side * .16f;
                        Block(PrimitiveType.Cube, new Vector3(mid, 1.65f, zf), new Vector3(1.3f, 1.4f, .03f), pane).name = "Window";
                        Block(PrimitiveType.Cube, new Vector3(mid, 1.65f, zf - side * .02f), new Vector3(.06f, 1.4f, .03f), trim).name = "Mullion";
                        Block(PrimitiveType.Cube, new Vector3(mid, .92f, zf - side * .03f), new Vector3(1.5f, .08f, .08f), trim).name = "Sill";
                        Block(PrimitiveType.Cube, new Vector3(mid, 2.38f, zf - side * .02f), new Vector3(1.5f, .08f, .05f), trim).name = "Head";
                    }
                }
            }
            // the ceiling, low, with a warm lamp in every bay
            var ceil = Block(PrimitiveType.Cube, new Vector3(0f, RoomH + .05f, 0f), new Vector3(46f, .1f, HallHalfZ * 2f + .6f), Flat(new Color(.62f, .58f, .53f), false));
            ceil.name = "Ceiling";
            ceil.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (float x = -17.5f; x <= 17.5f; x += HallBay)
            {
                var l = Block(PrimitiveType.Cylinder, new Vector3(x, RoomH - .04f, 0f), new Vector3(.5f, .03f, .5f), lamp);
                l.name = "CeilingLamp";
                l.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // a door at each end
            var door = Flat(new Color(.3f, .2f, .13f), false);
            foreach (float ex in new[] { -22.4f, 22.4f })
            {
                Face("EndWall", new Vector3(ex, RoomH / 2f, 0f), new Vector3(.4f, RoomH, HallHalfZ * 2f + .6f), FaceMat(wallSrc, HallHalfZ * 2f, RoomH, new Color(.55f, .47f, .38f)), atlas);
                Block(PrimitiveType.Cube, new Vector3(ex - Mathf.Sign(ex) * .22f, 1.05f, .8f), new Vector3(.05f, 2.1f, .95f), door).name = "Door";
                Block(PrimitiveType.Cube, new Vector3(ex - Mathf.Sign(ex) * .24f, 1.1f, .8f), new Vector3(.05f, 2.25f, 1.1f), trim).name = "DoorFrame";
            }
            // furniture and keepsakes along the walls (a hall's crates; BattleStage.Furniture.cs)
            foreach (var bay in bays) FurnishBay(bay, layout);
        }

        // ---- indoor, any other map: a facility hall ------------------------------------------------------------------------------
        const float HallHalfZ = 3.4f, HallH = 5.6f, HallBay = 5f;

        void BuildHall(SetLook look)
        {
            var layout = new System.Random(0x52);
            Block(PrimitiveType.Plane, Vector3.zero, new Vector3(4.4f, 1f, 1.6f),
                Tiled(look.floorIn, new Vector2(44f, 16f), new Color(.22f, .24f, .27f))).name = "Floor";
            // hazard lanes along both walls and a dashed centre lane
            var hazard = Hazard(new Vector2(44f / .5f, 1f));
            foreach (float z in new[] { -2.35f, 2.35f })
                Block(PrimitiveType.Cube, new Vector3(0f, .004f, z), new Vector3(44f, .01f, .18f), hazard).name = "DecoHazardLane";
            var paint = Flat(new Color(.78f, .8f, .74f), false);
            for (float x = -21f; x < 21f; x += 2f)
                Block(PrimitiveType.Cube, new Vector3(x, .004f, 0f), new Vector3(1f, .01f, .06f), paint).name = "DecoLaneDash";

            // (one tile per metre, like the map's own walls)
            var wallSrc = look.MainWall;
            bool wallAtlas = IsAtlas(wallSrc);
            var wall = FaceMat(wallSrc, 44f, HallH, new Color(.3f, .33f, .37f));
            var hard = Tiled(look.hardWall, IsAtlas(look.hardWall) ? new Vector2(1f, .5f) : new Vector2(1f, HallH), new Color(.29f, .32f, .37f));
            var steel = Tiled(look.steelWall, new Vector2(44f, 1f), new Color(.2f, .22f, .25f));
            var metal = Flat(new Color(.13f, .14f, .16f), false);
            var pipeA = Flat(new Color(.34f, .36f, .38f), false);
            var pipeB = Flat(new Color(.55f, .18f, .14f), false);
            var lamp = Flat(new Color(.86f, .95f, 1f), true);
            var warn = Flat(new Color(1f, .3f, .2f), true);
            var vent = Flat(new Color(.06f, .07f, .08f), false);
            for (int side = -1; side <= 1; side += 2)
            {
                float zw = side * (HallHalfZ + .15f);
                Face("HallWall", new Vector3(0f, HallH / 2f, zw), new Vector3(44f, HallH, .3f), wall, wallAtlas);
                Block(PrimitiveType.Cube, new Vector3(0f, .25f, zw - side * .17f), new Vector3(44f, .5f, .06f), steel).name = "Skirting";
                // two pipe runs high on the wall
                Pipe(new Vector3(0f, 3.7f, zw - side * .32f), .1f, pipeA);
                Pipe(new Vector3(0f, 4.05f, zw - side * .3f), .07f, side < 0 ? pipeB : pipeA);
                for (float x = -20f; x <= 20f; x += HallBay)
                {
                    Face("Pillar", new Vector3(x, HallH / 2f, zw - side * .3f), new Vector3(.6f, HallH, .5f), hard, IsAtlas(look.hardWall));
                    // a vent or a warning lamp between the pillars
                    float mid = x + HallBay * .5f;
                    if (mid > 21f) continue;
                    if (layout.NextDouble() < .55)
                        Block(PrimitiveType.Cube, new Vector3(mid, 2.4f, zw - side * .17f), new Vector3(1.2f, .7f, .04f), vent).name = "DecoVent";
                    else
                        Block(PrimitiveType.Cube, new Vector3(mid, 2.9f, zw - side * .18f), new Vector3(.16f, .16f, .06f), warn).name = "DecoWarnLamp";
                }
            }
            // the ceiling (no shadow from it: the sun must not black the hall out), beams across every bay, strip lights between them
            var ceil = Block(PrimitiveType.Cube, new Vector3(0f, HallH + .05f, 0f), new Vector3(46f, .1f, HallHalfZ * 2f + .6f), metal);
            ceil.name = "Ceiling";
            ceil.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (float x = -20f; x <= 20f; x += HallBay)
            {
                var beam = Block(PrimitiveType.Cube, new Vector3(x, HallH - .25f, 0f), new Vector3(.3f, .45f, HallHalfZ * 2f), metal);
                beam.name = "Beam";
                beam.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (x + HallBay * .5f > 21f) continue;
                foreach (float z in new[] { -1.6f, 1.6f })
                {
                    var l = Block(PrimitiveType.Cube, new Vector3(x + HallBay * .5f, HallH - .35f, z), new Vector3(1.8f, .06f, .16f), lamp);
                    l.name = "StripLight";
                    l.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            // a shutter at each end
            foreach (float ex in new[] { -22.4f, 22.4f })
            {
                Face("EndWall", new Vector3(ex, HallH / 2f, 0f), new Vector3(.4f, HallH, HallHalfZ * 2f + .6f), wall, wallAtlas);
                Block(PrimitiveType.Cube, new Vector3(ex - Mathf.Sign(ex) * .22f, 1.8f, 0f), new Vector3(.06f, 3.6f, 3.6f), steel).name = "Shutter";
                Block(PrimitiveType.Cube, new Vector3(ex - Mathf.Sign(ex) * .25f, 3.75f, 0f), new Vector3(.08f, .18f, 3.9f), hazard).name = "DecoShutterHazard";
            }
            // crate stacks along the walls (the map's crates; else steel drums' worth of hard blocks)
            var crate = Tiled(look.crate, Vector2.one, new Color(.45f, .36f, .2f));
            var stack = look.crates ? crate : steel;
            for (int i = 0; i < 9; i++)
            {
                float x = (float)(layout.NextDouble() * 38 - 19), z = (layout.NextDouble() < .5 ? -1 : 1) * (HallHalfZ - .75f);
                if (Mathf.Abs(Mathf.Abs(x) - ActorX) < 1.6f) continue;   // (clear of the fighters' own cover)
                int high = 1 + layout.Next(3);
                for (int k = 0; k < high; k++)
                {
                    var c = Block(PrimitiveType.Cube, new Vector3(x + (k == 2 ? .15f : 0f), .45f + k * .9f, z), Vector3.one * .9f, stack);
                    c.name = "Stack";
                    c.transform.localRotation = Quaternion.Euler(0f, (float)layout.NextDouble() * 12f - 6f, 0f);
                }
            }
        }

        void Pipe(Vector3 at, float r, Material m)
        {
            var p = Block(PrimitiveType.Cylinder, at, new Vector3(r * 2f, 22f, r * 2f), m);
            p.name = "Pipe";
            p.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        static Texture2D hazardTex;

        // yellow and black diagonal bands (tiled one per `tiles`)
        Material Hazard(Vector2 tiles)
        {
            if (hazardTex == null)
            {
                const int N = 32;
                hazardTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "SetHazard", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        px[y * N + x] = ((x + y) % N) < N / 2 ? new Color32(0xe8, 0xb4, 0x1c, 0xff) : new Color32(0x1a, 0x1b, 0x1d, 0xff);
                hazardTex.SetPixels32(px); hazardTex.Apply(true, false);
            }
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", hazardTex);
            m.SetTextureScale("_BaseMap", tiles);
            m.SetFloat("_Smoothness", .2f);
            ownMaterials.Add(m);
            return m;
        }

        // ---- outdoor: the street ---------------------------------------------------------------------------------------------------
        void BuildStreet(SetLook look)
        {
            var layout = new System.Random(0x51);
            Block(PrimitiveType.Plane, new Vector3(0f, 0f, 0f), new Vector3(4.4f, 1f, 1.6f),
                Tiled(look.floorOut, new Vector2(44f, 16f), new Color(.22f, .24f, .27f))).name = "Street";

            bool woodAtlas = IsAtlas(look.woodWall), hardAtlas = IsAtlas(look.hardWall);
            var wood = FaceMat(look.woodWall, 3.3f, 5f, new Color(.36f, .3f, .24f));
            var hard = FaceMat(look.hardWall, 3.3f, 5f, new Color(.29f, .32f, .37f));
            var steelFront = Tiled(look.steelWall, new Vector2(3f, 5f), new Color(.2f, .22f, .25f));
            var windowDark = Flat(new Color(.04f, .05f, .07f), false);
            var windowLit = Flat(new Color(1f, .74f, .38f), true);
            // the fronts in the map's own mix of walls; more windows lit the darker it is
            int total = Mathf.Max(1, look.wood + look.hard + look.steel);
            float pWood = look.wood / (float)total, pSteel = look.steel / (float)total;
            if (look.wood + look.hard + look.steel == 0) pWood = .5f;
            double litChance = look.night ? .4 : look.dusk ? .25 : .06;
            const float facade = 3.3f, depth = 2.6f;
            for (int side = -1; side <= 1; side += 2)
                for (float x = -21f; x < 21f; x += 3.5f)
                {
                    float h = 3.4f + (float)layout.NextDouble() * 3.4f;
                    float zc = side * (facade + depth / 2f);
                    double pick = layout.NextDouble();
                    var front = pick < pWood ? wood : pick < pWood + pSteel ? steelFront : hard;
                    bool frontAtlas = front == wood ? woodAtlas : front == hard && hardAtlas;
                    Face("Building", new Vector3(x + 1.75f, h / 2f, zc), new Vector3(3.3f, h, depth), front, frontAtlas);
                    for (float wy = 1.5f; wy < h - .6f; wy += 1.7f)
                        for (int wx = 0; wx < 2; wx++)
                        {
                            var mat = layout.NextDouble() < litChance ? windowLit : windowDark;
                            Block(PrimitiveType.Cube, new Vector3(x + .95f + wx * 1.6f, wy, side * (facade - .02f)), new Vector3(.7f, .95f, .06f), mat).name = "Window";
                        }
                }
            // the street's ends, so a long lens never looks into the void
            foreach (float ex in new[] { -22.5f, 22.5f })
                Face("EndBlock", new Vector3(ex, 3.5f, 0f), new Vector3(1.5f, 7f, 12f), hard, hardAtlas);

            // rubble along the kerbs, three lamp posts
            for (int i = 0; i < 26; i++)
            {
                float x = (float)(layout.NextDouble() * 36 - 18), z = (float)(layout.NextDouble() < .5 ? -1 : 1) * (2.4f + (float)layout.NextDouble() * .8f);
                float s = .08f + (float)layout.NextDouble() * .22f;
                var r = Block(PrimitiveType.Cube, new Vector3(x, s / 2f, z), new Vector3(s * 1.3f, s, s), hard);
                r.name = "Rubble";
                r.transform.localRotation = Quaternion.Euler(0f, (float)layout.NextDouble() * 90f, 0f);
            }
            var pole = Flat(new Color(.12f, .13f, .15f), false);
            foreach (var p in new[] { new Vector3(-1.2f, 0f, 2.9f), new Vector3(9.5f, 0f, -2.9f), new Vector3(-11f, 0f, -2.9f) })
            {
                Block(PrimitiveType.Cylinder, p + new Vector3(0f, 1.6f, 0f), new Vector3(.09f, 1.6f, .09f), pole).name = "LampPost";
                Block(PrimitiveType.Cube, p + new Vector3(0f, 3.2f, -Mathf.Sign(p.z) * .3f), new Vector3(.22f, .1f, .6f), pole).name = "LampArm";
                Block(PrimitiveType.Cube, p + new Vector3(0f, 3.12f, -Mathf.Sign(p.z) * .55f), new Vector3(.2f, .06f, .3f), windowLit).name = "Lamp";
            }
        }

        // ---- outdoor, the street operation (HouseStreetStage): a yard between timber houses ----------------------------------------
        // The lawn, on the far side (what the cameras look at) three one-storey houses in the map's siding — trimmed windows, a door
        // and its step, shingled eaves and roof — with hedges in the gaps; on the near side a white picket fence, the sidewalk and
        // the road; a hedge closes each end. The set's own materials (Resources/Operation/Street), plain colours where one is missing.
        void BuildYard(SetLook look)
        {
            var layout = new System.Random(0x57);
            Material Street(string name) => Resources.Load<Material>(HouseStreetStage.Folder + name);
            var lawn = Tiled(Street("M_Street_Lawn"), new Vector2(44f / 6f, 16f / 6f), new Color(.3f, .42f, .2f));
            Block(PrimitiveType.Plane, Vector3.zero, new Vector3(4.4f, 1f, 1.6f), lawn).name = "Lawn";

            const float front = 3.3f, depth = 4f, wallH = 3.3f, houseL = 11f;
            bool atlas = IsAtlas(look.hardWall);
            var siding = FaceMat(look.hardWall, houseL, wallH, new Color(.42f, .34f, .27f));
            var roof = Street("M_Street_FarRoof") ?? Flat(new Color(.3f, .31f, .33f), false);
            var trim = Street("M_Street_White") ?? Flat(new Color(.9f, .88f, .82f), false);
            var hedge = Street("M_Street_Hedge") ?? Flat(new Color(.2f, .36f, .16f), false);
            var concrete = Street("M_Street_FarConcrete") ?? Flat(new Color(.6f, .6f, .58f), false);
            var paneDark = Flat(new Color(.1f, .14f, .19f), false);
            var paneLit = Flat(new Color(1f, .74f, .38f), true);
            var door = Flat(new Color(.3f, .2f, .14f), false);
            var gable = Flat(new Color(.36f, .29f, .22f), false);
            double litChance = look.night ? .5 : look.dusk ? .3 : .08;

            foreach (float cx in new[] { -15f, 0f, 15f })
            {
                Face("HouseFront", new Vector3(cx, wallH / 2f, front + depth / 2f), new Vector3(houseL, wallH, depth), siding, atlas);
                Block(PrimitiveType.Cube, new Vector3(cx, wallH + .12f, front + depth / 2f - .3f), new Vector3(houseL + .8f, .24f, depth + .8f), roof).name = "Eave";
                // a gable roof: two slopes meeting over the middle, the gable ends filled in steps under them
                foreach (float s in new[] { -1f, 1f })
                {
                    var slope = Block(PrimitiveType.Cube, new Vector3(cx, wallH + .9f, front + depth / 2f + s * 1.12f), new Vector3(houseL + .8f, .2f, 2.75f), roof);
                    slope.name = "Roof";
                    slope.transform.localRotation = Quaternion.Euler(s * 32f, 0f, 0f);
                    for (int g = 0; g < 3; g++)
                        Block(PrimitiveType.Cube, new Vector3(cx + s * (houseL / 2f - .06f), wallH + .42f + g * .4f, front + depth / 2f),
                            new Vector3(.12f, .4f, 3.1f - g * 1.2f), gable).name = "Gable";
                }
                foreach (float wx in new[] { -3.7f, 3.7f })
                {
                    Block(PrimitiveType.Cube, new Vector3(cx + wx, 1.75f, front - .03f), new Vector3(1.4f, 1.6f, .08f), trim).name = "WindowTrim";
                    Block(PrimitiveType.Cube, new Vector3(cx + wx, 1.75f, front - .05f), new Vector3(1.15f, 1.35f, .08f),
                        layout.NextDouble() < litChance ? paneLit : paneDark).name = "Window";
                    Block(PrimitiveType.Cube, new Vector3(cx + wx, 1.75f, front - .08f), new Vector3(.07f, 1.35f, .05f), trim).name = "Mullion";
                }
                Block(PrimitiveType.Cube, new Vector3(cx, 1.15f, front - .03f), new Vector3(1.25f, 2.3f, .08f), trim).name = "DoorFrame";
                Block(PrimitiveType.Cube, new Vector3(cx, 1.08f, front - .05f), new Vector3(1f, 2.1f, .08f), door).name = "Door";
                Block(PrimitiveType.Cube, new Vector3(cx, .09f, front - .5f), new Vector3(2.2f, .18f, 1f), concrete).name = "Step";
            }
            // hedges in the gaps between the houses and across each end
            foreach (float gx in new[] { -7.5f, 7.5f })
                Block(PrimitiveType.Cube, new Vector3(gx, .85f, front + 1.1f), new Vector3(4.2f, 1.7f, 1f), hedge).name = "Hedge";
            foreach (float ex in new[] { -22.5f, 22.5f })
                Block(PrimitiveType.Cube, new Vector3(ex, 1.4f, 0f), new Vector3(1.4f, 2.8f, 14f), hedge).name = "EndHedge";

            // the near side: picket fence, sidewalk, road
            const float fenceZ = -3.2f;
            foreach (float ry in new[] { .35f, .8f })
                Block(PrimitiveType.Cube, new Vector3(0f, ry, fenceZ + .03f), new Vector3(42f, .07f, .04f), trim).name = "FenceRail";
            for (float x = -21f; x <= 21f; x += 3f)
                Block(PrimitiveType.Cube, new Vector3(x, .52f, fenceZ), new Vector3(.1f, 1.05f, .1f), trim).name = "FencePost";
            for (float x = -14f; x <= 14f; x += .36f)
                Block(PrimitiveType.Cube, new Vector3(x, .47f, fenceZ - .02f), new Vector3(.09f, .9f, .03f), trim).name = "Picket";
            Block(PrimitiveType.Cube, new Vector3(0f, .03f, -4.6f), new Vector3(44f, .06f, 2f), concrete).name = "Sidewalk";
            Block(PrimitiveType.Cube, new Vector3(0f, .02f, -6.9f), new Vector3(44f, .04f, 2.4f), Flat(new Color(.16f, .16f, .17f), false)).name = "Road";

            var pole = Street("M_Street_Pole") ?? Flat(new Color(.12f, .13f, .15f), false);
            var p = new Vector3(9.5f, 0f, -4.1f);
            Block(PrimitiveType.Cylinder, p + new Vector3(0f, 1.6f, 0f), new Vector3(.09f, 1.6f, .09f), pole).name = "LampPost";
            Block(PrimitiveType.Cube, p + new Vector3(0f, 3.2f, .3f), new Vector3(.22f, .1f, .6f), pole).name = "LampArm";
            Block(PrimitiveType.Cube, p + new Vector3(0f, 3.12f, .55f), new Vector3(.2f, .06f, .3f), paneLit).name = "Lamp";
        }

        // cover beside each fighter and a barricade further back (both sets)
        void BuildCover(SetLook look)
        {
            // a house room: furniture instead (BattleStage.Furniture.cs)
            if (look.indoor && look.woody) { BuildFurnitureCover(); return; }
            var crate = Tiled(look.crate, Vector2.one, new Color(.45f, .36f, .2f));
            var hard = Tiled(look.hardWall, IsAtlas(look.hardWall) ? new Vector2(1.8f, .5f) : new Vector2(1.8f, .64f), new Color(.29f, .32f, .37f));
            foreach (float dir in new[] { 1f, -1f })
            {
                float ax = -dir * ActorX;
                // behind each fighter (as the cameras see them), so the cover frames the shot instead of blocking it
                Block(PrimitiveType.Cube, new Vector3(ax - dir * .75f, .45f, .95f), Vector3.one * .9f, crate).name = "Cover";
                Block(PrimitiveType.Cube, new Vector3(ax - dir * 1.3f, .3f, 1.75f), new Vector3(.8f, .6f, .6f), crate).name = "Cover";
                Block(PrimitiveType.Cube, new Vector3(ax - dir * 2.6f, .32f, -1.1f), new Vector3(1.8f, .64f, .5f), hard).name = "Barricade";
            }
        }

        static bool IsIndoor(ICombatUnit u)
        {
            var map = MapLibrary.Current;
            if (map == null || u == null) return false;
            int x = Mathf.RoundToInt(u.X), y = Mathf.RoundToInt(u.Y);
            if (x < 0 || y < 0 || x >= map.width || y >= map.height) return false;
            return map.TerrainAt(x, y) != MapTerrain.Out;
        }

        GameObject Block(PrimitiveType type, Vector3 local, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static Material FindMapMaterial(string name)
        {
            var root = GameObject.Find("Blindside_MapRoot");
            if (root == null) return null;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name.StartsWith(name, StringComparison.Ordinal)) return m;
            return null;
        }

        Material Tiled(Material src, Vector2 tiles, Color fallback)
        {
            Material m;
            if (src != null) { m = new Material(src); m.mainTextureScale = tiles; }
            else
            {
                m = new Material(Blindside.Rendering.ToonShader.Lit);
                m.SetColor("_BaseColor", fallback);
                m.SetFloat("_Smoothness", .15f);
            }
            ownMaterials.Add(m);
            return m;
        }

        Material Flat(Color c, bool unlit)
        {
            var m = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            if (!unlit) m.SetFloat("_Smoothness", .1f);
            ownMaterials.Add(m);
            return m;
        }

        // ================================================================
        //  Effects (unscaled time)
        // ================================================================
        static Material fxTemplate;

        static Material FxMaterial(Color c)
        {
            if (fxTemplate == null)
            {
                fxTemplate = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
                fxTemplate.SetFloat("_Surface", 1f);
                fxTemplate.SetFloat("_Blend", 0f);
                fxTemplate.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                fxTemplate.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                fxTemplate.SetFloat("_ZWrite", 0f);
                fxTemplate.SetOverrideTag("RenderType", "Transparent");
                fxTemplate.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                fxTemplate.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            var m = new Material(fxTemplate);
            m.SetColor("_BaseColor", c); m.SetColor("_Color", c);
            return m;
        }

        GameObject Primitive(PrimitiveType type, Color c, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, true);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = FxMaterial(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void Beam(Vector3 a, Vector3 b, Color c, float width, float seconds)
        {
            var d = b - a;
            var go = Primitive(PrimitiveType.Cube, c, (a + b) * .5f, new Vector3(width, width, d.magnitude));
            go.transform.rotation = Quaternion.LookRotation(d.sqrMagnitude > 1e-6f ? d : Vector3.right, Vector3.up);
            fx.Add(new Fx(go, seconds, Fx.Kind.Fade));
        }

        void Blob(Vector3 at, Color c, float size, float seconds)
        {
            var go = Primitive(PrimitiveType.Sphere, c, at, Vector3.one * size);
            fx.Add(new Fx(go, seconds, Fx.Kind.Pop));
        }

        Vector3 RandomDir(float upBias)
        {
            var v = new Vector3((float)(rng.NextDouble() * 2 - 1), (float)rng.NextDouble() * upBias, (float)(rng.NextDouble() * 2 - 1));
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.up;
        }

        void Sparks(Vector3 at, Color c, int n, float speed)
        {
            for (int i = 0; i < n; i++)
            {
                var go = Primitive(PrimitiveType.Cube, c, at, Vector3.one * (.02f + (float)rng.NextDouble() * .025f));
                fx.Add(new Fx(go, .22f + (float)rng.NextDouble() * .18f, Fx.Kind.Part) { velocity = RandomDir(1.4f) * speed * (.5f + (float)rng.NextDouble() * .7f), gravity = 7f });
            }
        }

        void Chips(Vector3 at, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var go = Primitive(PrimitiveType.Cube, new Color(.55f, .55f, .52f, 1f), at, Vector3.one * (.03f + (float)rng.NextDouble() * .04f));
                fx.Add(new Fx(go, .5f + (float)rng.NextDouble() * .3f, Fx.Kind.Part) { velocity = RandomDir(2f) * (1.6f + (float)rng.NextDouble() * 1.4f), gravity = 9f });
            }
        }

        void Dust(Vector3 at, int n, float size)
        {
            for (int i = 0; i < n; i++)
            {
                var p = at + new Vector3((float)(rng.NextDouble() - .5) * .3f, (float)rng.NextDouble() * .15f, (float)(rng.NextDouble() - .5) * .3f);
                var go = Primitive(PrimitiveType.Sphere, new Color(.62f, .6f, .56f, .45f), p, Vector3.one * size * (.6f + (float)rng.NextDouble() * .5f));
                fx.Add(new Fx(go, .55f + (float)rng.NextDouble() * .3f, Fx.Kind.Puff) { velocity = new Vector3(0f, .35f, 0f) });
            }
        }

        void Casing(BattleActor s)
        {
            var at = s.Muzzle + new Vector3(-s.Dir * .35f, -.02f, .05f);
            var go = Primitive(PrimitiveType.Cube, new Color(.86f, .66f, .25f, 1f), at, new Vector3(.025f, .025f, .06f));
            var v = new Vector3(-s.Dir * (.4f + (float)rng.NextDouble() * .6f), 1.6f + (float)rng.NextDouble() * .8f, -.8f - (float)rng.NextDouble() * .7f);
            fx.Add(new Fx(go, .7f, Fx.Kind.Part) { velocity = v, gravity = 9.8f, spin = 900f });
        }

        void FlashLight(Vector3 at, Color c, float intensity, float range, float seconds)
        {
            var go = new GameObject("MuzzleLight");
            go.transform.SetParent(transform, true);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            fx.Add(new Fx(go, seconds, Fx.Kind.Light) { light = l, lightIntensity = intensity });
        }

        void Popup(BattleActor over, string text, Color c, float size)
        {
            var go = new GameObject("Popup");
            go.transform.SetParent(transform, true);
            // Several hits in a row stack upward instead of drawing over each other.
            float now = Time.unscaledTime;
            over.popupStack = now - over.lastPopup < .5f ? over.popupStack + 1 : 0;
            over.lastPopup = now;
            go.transform.position = over.Head + Vector3.up * (.28f + over.popupStack * .2f) + new Vector3(0f, 0f, over.popupStack % 2 == 0 ? 0f : -.15f);
            var t = go.AddComponent<TextMeshPro>();
            t.text = text;
            UIFonts.Auto(t, true);
            t.fontSize = size;
            t.color = c;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = .22f;
            t.outlineColor = new Color32(0x10, 0x14, 0x1a, 0xff);
            t.rectTransform.sizeDelta = new Vector2(4f, 2f);
            fx.Add(new Fx(go, .85f, Fx.Kind.Rise) { text = t });
        }

        sealed class Fx
        {
            public enum Kind { Fade, Pop, Rise, Part, Puff, Light }
            public readonly GameObject go;
            readonly float t0, dur;
            readonly Kind kind;
            readonly Vector3 p0, s0;
            readonly Material mat;
            readonly Color c0;
            public TMP_Text text;
            public Vector3 velocity;
            public float gravity, spin;
            public Light light;
            public float lightIntensity;

            public Fx(GameObject go, float dur, Kind kind)
            {
                this.go = go; this.dur = dur; this.kind = kind;
                t0 = Time.unscaledTime;
                p0 = go.transform.position; s0 = go.transform.localScale;
                // Effects own their material; a popup's renderer carries the TMP font material — never touched.
                var r = kind == Kind.Rise || kind == Kind.Light ? null : go.GetComponent<MeshRenderer>();
                if (r != null) { mat = r.sharedMaterial; c0 = mat.GetColor("_BaseColor"); }
            }

            public void Release() { if (mat != null) Destroy(mat); }

            public bool Tick(float now, float dt, Quaternion camRot)
            {
                if (go == null) return false;
                float p = (now - t0) / dur;
                if (p >= 1f) { Release(); return false; }
                var tr = go.transform;
                switch (kind)
                {
                    case Kind.Fade: SetAlpha(1f - p); break;
                    case Kind.Pop: tr.localScale = s0 * (1f + p * .8f); SetAlpha(1f - p); break;
                    case Kind.Puff:
                        tr.localScale = s0 * (1f + p * 1.6f);
                        tr.position += velocity * dt;
                        SetAlpha(1f - p);
                        break;
                    case Kind.Part:
                    {
                        var pos = tr.position + velocity * dt;
                        velocity.y -= gravity * dt;
                        if (pos.y < .01f) { pos.y = .01f; velocity *= .35f; velocity.y = Mathf.Abs(velocity.y) * .3f; }
                        tr.position = pos;
                        if (spin != 0f) tr.Rotate(spin * dt, spin * .6f * dt, 0f, Space.Self);
                        SetAlpha(p < .7f ? 1f : 1f - (p - .7f) / .3f);
                        break;
                    }
                    case Kind.Light:
                        if (light != null) light.intensity = lightIntensity * (1f - p);
                        break;
                    case Kind.Rise:
                    {
                        float e = 1f - (1f - p) * (1f - p);
                        tr.position = p0 + Vector3.up * (.22f * e);
                        tr.rotation = camRot;
                        float k = Mathf.Clamp01(p / .12f);
                        tr.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, k);
                        if (text != null) text.alpha = Mathf.Clamp01((1f - p) / .3f);
                        break;
                    }
                }
                return true;
            }

            void SetAlpha(float a)
            {
                if (mat == null) return;
                var c = c0; c.a *= Mathf.Clamp01(a);
                mat.SetColor("_BaseColor", c); mat.SetColor("_Color", c);
            }
        }

        // ================================================================
        //  Actor: a script-less copy of a unit's figure, posed on the stage
        // ================================================================
        /// <summary>The front of a body from its shoulders (left → right across, up): flat on the ground, not normalised.</summary>
        public static Vector3 FaceForward(Vector3 leftShoulder, Vector3 rightShoulder)
        {
            var across = rightShoulder - leftShoulder; across.y = 0f;
            var f = Vector3.Cross(across, Vector3.up);
            f.y = 0f;
            return f;
        }

        sealed class BattleActor
        {
            public ICombatUnit Unit { get; private set; }
            public float Dir { get; private set; }   // +1 faces +x (stands on the left), -1 faces -x
            public Vector3 Home => home;
            public bool Dead => deathT0 >= 0f;
            public float lastPopup = -9f;
            public int popupStack;
            Transform root;
            Vector3 home, torsoL, headL, labelL, muzzleL;
            Material[] mats; Color[] baseColors;
            float step, stepTarget, recoil, knock, flashT = -1f, flashCrit, deathT0 = -1f, bobPhase;

            public Vector3 Torso => root.TransformPoint(torsoL);
            // the head: the copy's own head bone as it is posed (the spot captured from the field figure when there is none)
            public Vector3 Head => headBone != null ? headBone.position + Vector3.up * (.03f * Scale) : root.TransformPoint(headL);
            /// <summary>Where the face looks, flat: between the chest's front (from the shoulders) and the aim down the street — the
            /// aim pose stands bladed, so the street's ±x alone can put a close-up behind the head.</summary>
            public Vector3 FaceDir
            {
                get
                {
                    var aim = new Vector3(Dir, 0f, 0f);
                    if (lUpper == null || rUpper == null) return aim;
                    var chest = FaceForward(lUpper.position, rUpper.position);
                    if (chest.sqrMagnitude < 1e-4f) return aim;
                    if (Vector3.Dot(chest, aim) < 0f) chest = -chest;   // (a rig whose left / right are swapped)
                    var f = (chest + aim * 1.4f); f.y = 0f;
                    return f.sqrMagnitude > 1e-4f ? f.normalized : aim;
                }
            }
            Transform headBone, lUpper, rUpper;
            public Vector3 Label => root.TransformPoint(labelL);
            // the copied gun's own muzzle (it moves with the hands); a figure without a gun: the spot captured at the copy
            Transform muzzleT;
            public Vector3 Muzzle => muzzleT != null ? muzzleT.position : root.TransformPoint(muzzleL);

            public static BattleActor Create(ICombatUnit u, Transform parent, Vector3 home, float dir)
            {
                var view = u.View;
                var src = ((Component)view).transform;
                var a = new BattleActor { Unit = u, Dir = dir, home = home, bobPhase = dir > 0 ? 0f : 1.7f };
                a.torsoL = src.InverseTransformPoint(view.TorsoPoint);
                a.headL = src.InverseTransformPoint(view.HeadPoint);
                a.labelL = src.InverseTransformPoint(view.LabelPoint);
                var facingDir = GridSpace.FacingToWorldDirection(u.Facing);
                var muzzle = view is UnitView uv ? uv.MuzzlePoint : view.TorsoPoint + facingDir * .55f;
                a.muzzleL = src.InverseTransformPoint(muzzle);

                // Instantiate under an inactive holder so no Awake runs, then strip every script and collider.
                var hold = new GameObject("BattleStage_Hold");
                hold.SetActive(false);
                var clone = UnityEngine.Object.Instantiate(src.gameObject, hold.transform);
                var scripts = clone.GetComponentsInChildren<MonoBehaviour>(true);
                for (int i = scripts.Length - 1; i >= 0; i--)
                    try { UnityEngine.Object.DestroyImmediate(scripts[i]); } catch (Exception ex) { Debug.LogException(ex); }
                foreach (var c in clone.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var t in clone.GetComponentsInChildren<Transform>(true))
                    if (t != null && t != clone.transform && (t.name == "HealthBar" || t.name == "FacingIndicator" || t.name == "Ring" || t.name == "SelectionRing" || t.name == HoloUnitMarker.ObjectName))
                        UnityEngine.Object.DestroyImmediate(t.gameObject);
                clone.SetActive(true);
                clone.name = "Actor_" + (u is Blindside.Movement.IOperatorNamed n ? n.Kr : "Unit");
                a.root = clone.transform;
                a.root.SetParent(parent, true);
                UnityEngine.Object.DestroyImmediate(hold);

                // Own material copies at full opacity (the field figure may be dimmed, hidden from the player or fading out).
                var list = new List<Material>(); var cols = new List<Color>();
                foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
                {
                    r.forceRenderingOff = false;
                    var shared = r.sharedMaterials;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        if (shared[i] == null) continue;
                        var m = new Material(shared[i]);
                        var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                        c.a = 1f;
                        SetColor(m, c);
                        shared[i] = m; list.Add(m); cols.Add(c);
                    }
                    r.sharedMaterials = shared;
                }
                a.mats = list.ToArray(); a.baseColors = cols.ToArray();

                // Yaw only: FromToRotation picks an arbitrary axis for opposite vectors and could flip the figure under the floor.
                float yaw = Vector3.SignedAngle(new Vector3(facingDir.x, 0f, facingDir.z), dir > 0 ? Vector3.right : Vector3.left, Vector3.up);
                a.root.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * src.rotation;
                a.root.position = home;

                // A model with clips: the copy gets its own animator (scripts were stripped), aiming down the street.
                if (view is UnitView sv && sv.UnitAnimator != null && sv.ModelRoot != null)
                {
                    var bodyPath = RelativePath(src, sv.ModelRoot);
                    var body = bodyPath == null ? a.root : a.root.Find(bodyPath);
                    var anim = body != null ? body.GetComponentInChildren<Animator>(true) : null;
                    if (anim != null)
                    {
                        a.anim = clone.AddComponent<UnitAnimator>();
                        a.anim.Init(anim, sv.UnitAnimator.Profile, body);
                        a.anim.CopyFootAxes(sv.UnitAnimator);
                        a.anim.ForceAim = true;
                        a.anim.AimYaw = dir > 0 ? 90f : 270f;
                        if (anim.isHuman)
                        {
                            a.headBone = anim.GetBoneTransform(HumanBodyBones.Head);
                            a.lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                            a.rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                        }
                        // the copied gun: hands on it, raised to the eye like the field figure's
                        if (sv.GunObjectName != null)
                        {
                            var gun = UnitAnimator.FindDeep(body, sv.GunObjectName);
                            a.anim.Gun = GunRig.Bind(anim, gun, sv.GunSetup);
                            if (gun != null) a.muzzleT = gun.Find("Muzzle");
                        }
                    }
                }
                return a;
            }

            UnitAnimator anim;
            bool AnimDeath => anim != null && anim.Profile != null && anim.Profile.death != null;

            static string RelativePath(Transform root, Transform t)
            {
                if (t == root) return null;
                var parts = new List<string>();
                for (var c = t; c != null && c != root; c = c.parent) parts.Insert(0, c.name);
                return string.Join("/", parts);
            }

            public void PlayFire() { if (anim != null) anim.PlayFire(); }

            public void Advance(bool on) => stepTarget = on ? .4f : 0f;
            float stillUntil = -1f, deathClock;
            public void Recoil() => recoil = .06f;

            /// <summary>The figure's height over the old 1 m capsule's (head at .8), at least 1.</summary>
            public float Scale => Mathf.Max(1f, headL.y / .8f);

            public void PlayDodge(bool blocked) { if (anim != null) anim.PlayDodge(blocked); }
            public void Flinch(float amount, bool flash)
            {
                knock = Mathf.Max(knock, amount);
                if (flash) { flashT = Time.unscaledTime; flashCrit = amount > .15f ? 1f : 0f; if (anim != null) anim.PlayHit(); }
            }
            public void Die()
            {
                if (deathT0 >= 0f) return;
                deathT0 = Time.unscaledTime;
                if (anim != null) anim.PlayDeath();
            }

            public void Tick(float now, float dt)
            {
                if (root == null) return;
                step = Mathf.MoveTowards(step, stepTarget, dt * 3.2f);
                recoil = Mathf.MoveTowards(recoil, 0f, dt * .9f);
                knock = Mathf.MoveTowards(knock, 0f, dt * 1.1f);
                // a knock-back (and its shake, and the settle after) is a shove, not steps: the legs stay planted
                if (knock > .001f || recoil > .001f) stillUntil = now + .25f;
                if (anim != null) anim.SuppressWalk = now < stillUntil;
                float x = Dir * (step - recoil - knock);
                float bob = deathT0 < 0f ? Mathf.Sin(now * 2.4f + bobPhase) * .012f : 0f;
                float shake = knock > .01f ? Mathf.Sin(now * 90f) * knock * .25f : 0f;
                root.position = home + new Vector3(x + shake, bob, 0f);

                float white = 0f;
                if (flashT >= 0f)
                {
                    float p = (now - flashT) / .22f;
                    if (p >= 1f) flashT = -1f; else white = 1f - p;
                }
                if (deathT0 >= 0f) deathClock += dt * Time.timeScale;   // (the fall keeps the director's hit stop and slow motion)
                if (deathT0 >= 0f && !AnimDeath)   // with a death clip the model falls by itself (at game time: slowed the same)
                {
                    // falls back, away from the opponent, and stays down in the street
                    float p = deathClock / .5f;
                    float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(p), 3f);
                    root.rotation = Quaternion.AngleAxis(Dir * 82f * e, Vector3.forward) * RestRotation();
                    root.position = home + new Vector3(x, 0f, 0f);
                }
                for (int i = 0; i < mats.Length; i++)
                {
                    var tint = flashCrit > 0f ? new Color(1f, .35f, .35f, 1f) : Color.white;
                    SetColor(mats[i], Color.Lerp(baseColors[i], tint, white * .85f));
                }
            }

            Quaternion rest;
            bool restSet;
            Quaternion RestRotation()
            {
                if (!restSet) { rest = root.rotation; restSet = true; }
                return rest;
            }

            public void DestroyMaterials()
            {
                if (mats == null) return;
                foreach (var m in mats) if (m != null) UnityEngine.Object.Destroy(m);
            }

            static void SetColor(Material m, Color c)
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            }
        }
    }
}
