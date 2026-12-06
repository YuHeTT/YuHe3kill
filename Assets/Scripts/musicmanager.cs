using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class musicmanager : MonoBehaviour
{

    public static musicmanager instance;
    public AudioSource bgm;
    public AudioSource shot;

    public AudioClip[] bgmclips;
    public AudioClip[] shotclips;//通用音效
    public List<AudioClip> shotMan;//男音效
    public List<AudioClip> shotGirl;//女音效

    private AudioClip currentbgmclip;


    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        PlayBGM(0); // Play the first BGM clip at the start
        bgm.loop = true;
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void PlayBGM(int index)
    {
        if (index < 0 || index >= bgmclips.Length)
        {
            Debug.LogWarning("Invalid BGM index: " + index);
            return;
        }
        AudioClip newClip = bgmclips[index];
        if (newClip != currentbgmclip)
        {
            bgm.clip = newClip;
            bgm.Play();
            currentbgmclip = newClip;
        }
    }

    public void PlayShot(int index)
    {
        if (index < 0 || index >= shotclips.Length)
        {
            Debug.LogWarning("Invalid Shot index: " + index);
            return;
        }
        AudioClip newClip = shotclips[index];
        shot.PlayOneShot(newClip);
    }

    public void PlayShot(string name,bool isman)
    {
        if (isman)
        {
            PlayShotMan(name);
        }
        else PlayShotGirl(name);
    }    
    public void PlayShotMan(string name)
    {
        AudioClip clip = shotMan.Find(c => c.name == name);
        if (clip != null)
        {
            shot.PlayOneShot(clip);
        }
        else
        {
            Debug.LogWarning("ShotMan clip not found: " + name);
        }
    }

    public void PlayShotGirl(string name)
    {
        AudioClip clip = shotGirl.Find(c => c.name == name);
        if (clip != null)
        {
            shot.PlayOneShot(clip);
        }
        else
        {
            Debug.LogWarning("ShotGirl clip not found: " + name);
        }
    }
}
