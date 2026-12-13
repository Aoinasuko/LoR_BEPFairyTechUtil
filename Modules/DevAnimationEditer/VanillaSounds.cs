namespace BEPFTU.DevAnimationEditer
{
    // Also embedded in each generated BehaviourAction. The clip always belongs
    // to the game. Only the short-lived player for this strike gets a new pitch.
    internal static class VanillaSounds
    {
        internal static global::Sound.SoundEffectPlayer Play(string name, float pitch)
        {
            if (string.IsNullOrEmpty(name) || !(pitch > 0f && pitch <= 3f)) return null;
            var clip = UnityEngine.Resources.Load<UnityEngine.AudioClip>("Sounds/" + name);
            if (clip == null) return null;

            var manager = SingletonBehavior<global::Sound.SoundEffectManager>.Instance;
            if (manager != null && manager.ReferencePlayer != null)
            {
                var player = manager.PlayClip(clip);
                if (player != null) player.source.pitch = pitch;
                return player;
            }

            // The Library can be open before the battle sound manager exists.
            // A non-looping SoundEffectPlayer destroys itself when its clip ends.
            var host = new UnityEngine.GameObject("Dice attack sound");
            var preview = host.AddComponent<global::Sound.SoundEffectPlayer>();
            preview.source = host.AddComponent<UnityEngine.AudioSource>();
            preview.source.pitch = pitch;
            float volume = GlobalGameManager.Instance.CurrentOption?.GetVolumeEffect() ?? 1f;
            preview.Init(-1, clip, false, volume);
            return preview;
        }
    }
}
