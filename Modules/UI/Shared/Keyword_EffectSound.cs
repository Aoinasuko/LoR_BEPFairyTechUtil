using System;
using System.Collections;
using System.IO;
using Sound;
using UnityEngine;
using UnityEngine.Networking;

namespace BEPKeywordSet
{
    internal sealed class Keyword_EffectSound
    {
        internal static readonly Keyword_EffectSound Burn = new Keyword_EffectSound("Burn.wav", 0.70f);
        internal static readonly Keyword_EffectSound Evolution = new Keyword_EffectSound("Evolution.wav", 0.60f);
        internal static readonly Keyword_EffectSound Resonance = new Keyword_EffectSound("Resonance.wav", 0.85f);

        private readonly string fileName;
        private readonly float volume;
        private AudioClip clip;
        private bool loading;

        private Keyword_EffectSound(string fileName, float volume)
        {
            this.fileName = fileName;
            this.volume = volume;
        }

        internal IEnumerator Load(string folder)
        {
            if (clip != null || loading) yield break;
            loading = true;
            try
            {
                string path = Path.Combine(folder, fileName);
                using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.WAV))
                {
                    yield return request.SendWebRequest();
                    if (!request.isNetworkError && !request.isHttpError)
                        clip = DownloadHandlerAudioClip.GetContent(request);
                    if (clip != null) clip.name = fileName;
                    else Debug.LogWarning("[BEPKeywordSet] Could not load " + path + ": " + request.error);
                }
            }
            finally { loading = false; }
        }

        internal SoundEffectPlayer Play()
        {
            var manager = SingletonBehavior<SoundEffectManager>.Instance;
            return clip != null && manager != null && manager.ReferencePlayer != null
                ? manager.PlayClip(clip, volume: volume) : null;
        }
    }
}
