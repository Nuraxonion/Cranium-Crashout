using UnityEngine;

/// <summary>
/// Player walking sound. Loops the Footstep clip from the SfxLibrary
/// (Assets/Resources/SfxLibrary.asset) while PlayerMovement says the player walks on the ground,
/// and stops when they stand still, fall or the game is paused.
/// PlayerMovement adds this component by itself, nothing to set up.
/// Switched off for now (GameFeatures.FootstepsEnabled = false): not added, and silent if it is there anyway.
/// </summary>
public class PlayerFootsteps : MonoBehaviour
{
    [Tooltip("How fast the sound fades out when the player stops (volume per second).")]
    [SerializeField] private float fadeOutSpeed = 8f;

    private AudioSource _source;
    private bool _walking;
    private float _volume = 0.5f;

    /// <summary>Called every frame by PlayerMovement.</summary>
    public void SetWalking(bool walking)
    {
        _walking = walking;
    }

    private void Update()
    {
        bool shouldPlay = GameFeatures.FootstepsEnabled && _walking && !PauseController.IsPausedNow;

        if (shouldPlay)
        {
            if (_source == null && !CreateSource())
            {
                return;
            }
            if (_source.outputAudioMixerGroup == null && AudioSettingsApplier.Instance != null)
            {
                _source.outputAudioMixerGroup = AudioSettingsApplier.Instance.SfxGroup;
            }
            _source.volume = _volume;
            if (!_source.isPlaying)
            {
                _source.Play();
            }
        }
        else if (_source != null && _source.isPlaying)
        {
            // Short fade so the step doesn't cut off with a click.
            _source.volume = Mathf.MoveTowards(_source.volume, 0f, fadeOutSpeed * Time.unscaledDeltaTime);
            if (_source.volume <= 0f)
            {
                _source.Stop();
            }
        }
    }

    private bool CreateSource()
    {
        SfxLibrary.Entry entry = GameSfx.Entry(SfxId.Footstep);
        if (entry == null || entry.clip == null)
        {
            return false; // no clip set up yet: silent, never an error
        }

        _volume = entry.volume;
        _source = gameObject.AddComponent<AudioSource>();
        _source.clip = entry.clip;
        _source.loop = true;
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;
        _source.pitch = 1f;
        _source.volume = _volume;
        if (AudioSettingsApplier.Instance != null)
        {
            _source.outputAudioMixerGroup = AudioSettingsApplier.Instance.SfxGroup;
        }
        return true;
    }
}
