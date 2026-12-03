using System;
using HotelTycoon.Core;
using UnityEngine;

namespace HotelTycoon.Audio
{
    /// <summary>
    /// Plays short gameplay cues through one AudioSource. It has no reference to any
    /// manager: GameManager forwards the events it already owns, so audio can be
    /// removed or replaced without touching gameplay.
    ///
    /// If a clip is missing the cue is silently skipped (greybox and headless runs),
    /// and the mute toggle is persisted with the save file.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour, ISaveable
    {
        [Header("Clips (one per SoundCue, in enum order)")]
        [Tooltip("Leave empty to disable a cue. Missing clips never log warnings.")]
        [SerializeField] private AudioClip[] _clips = new AudioClip[SoundCueCount.Value];

        [Header("Mix")]
        [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;

        [Tooltip("Muted state is saved and restored with the game.")]
        [SerializeField] private bool _muted;

        private AudioSource _source;

        private readonly int[] _dispatched = new int[SoundCueCount.Value];
        private SoundCue _lastCue = SoundCue.Notification;

        /// <summary>Number of cues actually sent to the AudioSource (mute aware).</summary>
        public int PlayedCount { get; private set; }

        public bool Muted => _muted;
        public SoundCue LastCue => _lastCue;
        public float Volume => _volume;

        /// <summary>Raised for every cue that actually reached the AudioSource.</summary>
        public event Action<SoundCue> CuePlayed;
        public event Action<bool> MuteChanged;

        public void Initialize()
        {
            if (_source == null)
            {
                _source = GetComponent<AudioSource>();
                if (_source == null)
                {
                    _source = gameObject.AddComponent<AudioSource>();
                }
            }

            if (_source != null)
            {
                _source.playOnAwake = false;
                _source.loop = false;
                _source.mute = _muted;
            }

            if (_clips == null || _clips.Length != SoundCueCount.Value)
            {
                AudioClip[] resized = new AudioClip[SoundCueCount.Value];
                if (_clips != null)
                {
                    for (int i = 0; i < _clips.Length && i < resized.Length; i++)
                    {
                        resized[i] = _clips[i];
                    }
                }

                _clips = resized;
            }
        }

        /// <summary>
        /// Records and plays one cue. Dispatch is counted even while muted so the UI and
        /// the QA suite can prove the event wiring still works.
        /// </summary>
        public void Play(SoundCue cue)
        {
            int index = Mathf.Clamp((int)cue, 0, SoundCueCount.Value - 1);
            _dispatched[index]++;
            _lastCue = cue;

            if (_muted)
            {
                return;
            }

            if (_source != null && _clips != null && index < _clips.Length && _clips[index] != null)
            {
                _source.PlayOneShot(_clips[index], _volume);
            }

            PlayedCount++;
            CuePlayed?.Invoke(cue);
        }

        /// <summary>How many times a cue has been dispatched, muted or not.</summary>
        public int DispatchCount(SoundCue cue)
        {
            int index = Mathf.Clamp((int)cue, 0, SoundCueCount.Value - 1);
            return _dispatched[index];
        }

        public bool ToggleMute()
        {
            SetMuted(!_muted);
            return _muted;
        }

        public void SetMuted(bool muted)
        {
            if (_muted == muted)
            {
                return;
            }

            _muted = muted;

            if (_source != null)
            {
                _source.mute = _muted;
            }

            MuteChanged?.Invoke(_muted);
        }

        // ----- Persistence ---------------------------------------------------

        public void WriteTo(HotelSaveData data)
        {
            data.audioMuted = _muted;
        }

        public void ReadFrom(HotelSaveData data)
        {
            SetMuted(data.audioMuted);
        }
    }
}
