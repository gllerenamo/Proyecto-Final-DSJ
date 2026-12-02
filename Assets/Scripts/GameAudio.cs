using UnityEngine;

public sealed class GameAudio : MonoBehaviour
{
    [SerializeField] private AudioClip backgroundMusic;
    [SerializeField] private AudioClip hornClip;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.3f;
    [SerializeField, Range(0f, 1f)] private float hornVolume = 0.8f;

    private AudioSource hornSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        var prefab = Resources.Load<GameObject>("GameAudio");
        if (prefab != null)
            Instantiate(prefab);
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);

        var musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.volume = musicVolume;
        musicSource.clip = backgroundMusic;
        musicSource.Play();

        hornSource = gameObject.AddComponent<AudioSource>();
        hornSource.playOnAwake = false;
        hornSource.volume = hornVolume;
    }

    private void OnEnable() => PlayerController.OnPlayerHonk += PlayHorn;

    private void OnDisable() => PlayerController.OnPlayerHonk -= PlayHorn;

    private void PlayHorn() => hornSource.PlayOneShot(hornClip);
}
