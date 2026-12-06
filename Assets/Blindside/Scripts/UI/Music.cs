// Background music: 2D AudioSources that outlive scene loads (DontDestroyOnLoad), with fades on the unscaled clock (hit-stop
// and pauses don't touch it). SceneEntry asks for each scene's track: the title plays TitleTrack (Resources/Music/TacticalBlue, "Tactical
// Blue"); every other scene fades it out (1 s) — the battle then starts BattleTrack itself once the placing is done (MatchBootstrap). The same clip asked for again keeps playing (no restart). Volume: Base × the master
// volume (AudioListener). A track may come in two parts (PlayThen): its body once, then a tail looped for as long as it lasts — the second
// source is scheduled on the audio clock to start the sample the body ends, so there is no gap.
// The engagements (SetIntense, from the battle cinematic): a track with a heated version beside it (<track>_Battle, the same tempo from the
// same first beat) crossfades into it at the very same playback position — the map's theme turning into its battle arrangement — and
// back out once the fight is over, the theme having gone on underneath all the while. Nothing is allocated per frame.
using UnityEngine;

namespace Blindside.UI
{
    public class Music : MonoBehaviour
    {
        public const string TitleTrack = "Music/TacticalBlue";
        /// <summary>The battle's track ("Tactical Grid"): from the first attack phase, once the deployment / preparation is done
        /// (MatchBootstrap); not in the tutorial. Its engagement version: Music/TacticalGrid_Battle.</summary>
        public const string BattleTrack = "Music/TacticalGrid";
        /// <summary>The operation's insertion ("Night Operation Briefing", 0:48–1:22) from the intro's start, then its held last chord
        /// (IntroTail, 1:22 on, looped) through the deployment — until the battle's track takes over (or, with none, the first attack phase
        /// fades it: MatchBootstrap).</summary>
        public const string IntroTrack = "Music/IntroBriefing", IntroTail = "Music/IntroBriefingTail";
        /// <summary>The training hall's track ("Drill Focus"): the tutorial's matches (TutorialDirector); its engagement version
        /// Music/TrainingHall_Battle. The alarm cuts it.</summary>
        public const string TrainingTrack = "Music/TrainingHall";
        /// <summary>A track's engagement version: the same path with this added (both start on the same beat at the same tempo).</summary>
        public const string IntenseSuffix = "_Battle";
        public const float Base = .7f, FadeIn = 1.5f, FadeOut = 1f;
        /// <summary>Into the engagement version quickly (the fight starts), back out slowly (it settles).</summary>
        public const float IntenseIn = .35f, IntenseOut = 1.2f;

        static Music inst;
        AudioSource src, tailSrc, altSrc;
        float level, target, speed, altMix, altTarget;
        AudioClip next, nextTail;
        string current, nextRes;   // (the track's resource path: its engagement version is found from it)

        bool Playing => src.isPlaying || tailSrc.isPlaying;

        static Music Instance()
        {
            if (inst != null) return inst;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<Music>();
            inst.src = NewSource(go);
            inst.tailSrc = NewSource(go);
            inst.altSrc = NewSource(go);
            return inst;
        }

        static AudioSource NewSource(GameObject go)
        {
            var s = go.AddComponent<AudioSource>();
            s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            s.volume = 0f;
            return s;
        }

        /// <summary>Plays the clip at `resource` (Resources path) looped, fading in; the one playing fades out first.</summary>
        public static void Play(string resource) => PlayThen(resource, null);

        /// <summary>Plays `resource` once, then `loopResource` looped seamlessly after it (null: `resource` itself looped).</summary>
        public static void PlayThen(string resource, string loopResource)
        {
            if (!Application.isPlaying) return;
            var clip = Resources.Load<AudioClip>(resource);
            if (clip == null) { Debug.LogWarning("[Music] missing " + resource); return; }
            var tail = string.IsNullOrEmpty(loopResource) ? null : Resources.Load<AudioClip>(loopResource);
            var m = Instance();
            if (m.src.clip == clip && m.Playing && m.next == null) { m.target = 1f; m.speed = 1f / FadeIn; return; }
            if (m.Playing && m.level > .01f) { m.next = clip; m.nextTail = tail; m.nextRes = resource; m.target = 0f; m.speed = 1f / FadeOut; return; }
            m.Begin(clip, tail, resource);
        }

        /// <summary>Fades the music out (it stops when silent).</summary>
        public static void Stop()
        {
            if (inst == null) return;
            inst.next = null; inst.nextTail = null; inst.nextRes = null; inst.target = 0f; inst.speed = 1f / FadeOut;
            inst.altTarget = 0f;
        }

        /// <summary>An engagement on screen (`on`) or over: the playing track's engagement version (<track>_Battle) crossfades in at the
        /// same playback position, or back out. Nothing happens for a track without one.</summary>
        public static void SetIntense(bool on)
        {
            if (!Application.isPlaying || inst == null) return;
            var m = inst;
            if (!on) { m.altTarget = 0f; return; }
            if (string.IsNullOrEmpty(m.current) || !m.src.isPlaying || m.next != null) return;
            var clip = Resources.Load<AudioClip>(m.current + IntenseSuffix);
            if (clip == null) return;
            if (!m.altSrc.isPlaying || m.altSrc.clip != clip)
            {
                // in step with the theme: the same time into it (both start on the same beat at the same tempo)
                m.altSrc.clip = clip;
                m.altSrc.loop = true;
                var main = m.src.clip;
                long at = main != null && main.frequency > 0 ? (long)m.src.timeSamples * clip.frequency / main.frequency : 0;
                m.altSrc.timeSamples = (int)(at % Mathf.Max(1, clip.samples));
                m.altSrc.volume = 0f;
                m.altSrc.Play();
            }
            m.altTarget = 1f;
        }

        void Begin(AudioClip clip, AudioClip tail, string resource)
        {
            next = null; nextTail = null; nextRes = null;
            current = resource;
            src.Stop(); tailSrc.Stop(); altSrc.Stop();
            altMix = altTarget = 0f;
            src.clip = clip;
            src.loop = tail == null;
            level = 0f; target = 1f; speed = 1f / FadeIn;
            src.volume = 0f; tailSrc.volume = 0f; altSrc.volume = 0f;
            if (tail == null) { src.Play(); return; }
            // the body, then the tail from the very sample it ends on
            double at = AudioSettings.dspTime + .05;
            src.PlayScheduled(at);
            tailSrc.clip = tail;
            tailSrc.loop = true;
            tailSrc.PlayScheduled(at + (double)clip.samples / clip.frequency);
        }

        void Update()
        {
            if (src == null) return;
            // (a script reload while playing keeps the old sources but not a newly added one)
            if (tailSrc == null) tailSrc = NewSource(gameObject);
            if (altSrc == null) altSrc = NewSource(gameObject);
            float dt = Time.unscaledDeltaTime;
            bool changed = false;
            if (level != target) { level = Mathf.MoveTowards(level, target, speed * dt); changed = true; }
            if (altMix != altTarget)
            {
                altMix = Mathf.MoveTowards(altMix, altTarget, dt / (altTarget > altMix ? IntenseIn : IntenseOut));
                changed = true;
            }
            if (changed)
            {
                // an equal-power crossfade between the theme and its engagement version
                float v = Base * level, a = altMix * Mathf.PI * .5f;
                src.volume = tailSrc.volume = v * Mathf.Cos(a);
                altSrc.volume = v * Mathf.Sin(a);
            }
            if (altMix <= 0f && altTarget <= 0f && altSrc.isPlaying) altSrc.Stop();
            if (level <= 0f && target <= 0f)
            {
                if (next != null) Begin(next, nextTail, nextRes);
                else if (Playing || altSrc.isPlaying) { src.Stop(); tailSrc.Stop(); altSrc.Stop(); }
            }
        }
    }
}
