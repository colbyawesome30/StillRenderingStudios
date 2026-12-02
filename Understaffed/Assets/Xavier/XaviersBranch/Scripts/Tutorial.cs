using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Video;

public class Tutorial : MonoBehaviour
{
    [SerializeField] private float voiceGain = 3f;
    public bool tutorialComplete;
    private PlayerInfo playerInfo;
    private Timer timer;
    public int TutorialStep;
    [SerializeField]private TMP_Text stepDescriptionText;
    [SerializeField]private TMP_Text stepNameText;
    [SerializeField]private Button stepNextButton;
    [SerializeField]private Button stepPreviousButton;
    [SerializeField]private RawImage videoDisplay;
    [SerializeField]private GameObject videoBorder;
    [SerializeField] private bool rememberCompletion = false;
    [SerializeField] private GameObject tutorialRoot;
    private const string CompleteKey = "TutorialComplete";

    public AudioSource audioSource;
    [SerializeField] private AudioClip buttonClick;

    [System.Serializable]public class StepInformation
    {
        public string stepName;
        public int stepID;
        public string stepDescription;
        public VideoClip video;
        public bool stepComplete;
        public bool pauseTimer;
        public bool freezeGame;
        public bool hasVideo => video != null;
        public AudioClip stepAudio;
    }
    [SerializeField] private AudioSource voiceSource;

    [SerializeField]public List<StepInformation> tutorialSteps = new List<StepInformation>();

    protected void Start()
    {
        playerInfo = Object.FindAnyObjectByType<PlayerInfo>();
        timer = Object.FindAnyObjectByType<Timer>();

        if (voiceSource == null)
        {
            voiceSource = gameObject.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false;
        }

        VoiceGain gainFilter = voiceSource.GetComponent<VoiceGain>();
        if (gainFilter == null) gainFilter = voiceSource.gameObject.AddComponent<VoiceGain>();
        gainFilter.gain = voiceGain;

        if (rememberCompletion && PlayerPrefs.GetInt(CompleteKey, 0) == 1)
        {
            tutorialComplete = true;
            if (playerInfo != null) playerInfo.TutorialComplete = true;
            if (tutorialRoot != null) tutorialRoot.SetActive(false);
            return;
        }

        if (!playerInfo.TutorialComplete)
        {
            Time.timeScale = 1;
            StartTutorial();
        }
    }

    public void CheckTimerPause()
    {
        if (timer == null) return;

        if (tutorialSteps[TutorialStep].pauseTimer)
        {
            timer.PauseTimer(true);
        }
        else
        {
            timer.PauseTimer(false);
        }
    }

    public void CheckGameFreeze()
    {
        if (tutorialSteps[TutorialStep].freezeGame)
        {
            Time.timeScale = 0;
        }
        else
        {
            Time.timeScale = 1;
        }
    }

    public void UpdatePreviousButtonState()
    {
        stepPreviousButton.interactable = TutorialStep > 0;
    }

    public void StartTutorial()
    {
        TutorialStep = 0;
        CheckTimerPause();
        CheckGameFreeze();
        SetText();
        CheckStepCompletion();
        UpdatePreviousButtonState();

        for (int i = 0; i < tutorialSteps.Count; i++)
        {
            tutorialSteps[i].stepID = i;
        }
    }
    
    public void EndTutorial()
    {
        Time.timeScale = 1;
        tutorialComplete = true;
        playerInfo.TutorialComplete = tutorialComplete;
        stepPreviousButton.interactable = false;
        stepNextButton.interactable = false;
        videoDisplay.enabled = false;
        if (timer != null) timer.PauseTimer(false);   // start the countdown

        if (rememberCompletion)
        {
            PlayerPrefs.SetInt(CompleteKey, 1);
            PlayerPrefs.Save();
        }
    }

    public void NextStep()
    {
        if (!tutorialSteps[TutorialStep].stepComplete)
        {
            Debug.Log("Step " + TutorialStep + " not complete yet, can't advance.");
            return;
        }

        if (TutorialStep < tutorialSteps.Count - 1)
        {
            TutorialStep++;
            SetText();
            CheckTimerPause();
            // CheckGameFreeze();
            CheckStepCompletion();
            UpdatePreviousButtonState();
            Debug.Log("Tutorial Step: " + TutorialStep);
            audioSource.PlayOneShot(buttonClick, 0.3f);
        }
        if (TutorialStep == tutorialSteps.Count - 1)
        {
            EndTutorial();
        }
    }
    public void PreviousStep()
    {
        if (TutorialStep > 0)
        {
            TutorialStep--;
            SetText();
            CheckTimerPause();
            // CheckGameFreeze();
            CheckStepCompletion();
        }
        UpdatePreviousButtonState();
        Debug.Log("Tutorial Step: " + TutorialStep);
        audioSource.PlayOneShot(buttonClick, 0.3f);
    }

    public void SetText()
    {
        videoDisplay.enabled = tutorialSteps[TutorialStep].hasVideo;
        videoBorder.SetActive(tutorialSteps[TutorialStep].hasVideo);
        stepNameText.text = tutorialSteps[TutorialStep].stepName;
        stepDescriptionText.text = tutorialSteps[TutorialStep].stepDescription;
        if (tutorialSteps[TutorialStep].video != null)
        {
            videoDisplay.GetComponent<VideoPlayer>().clip = tutorialSteps[TutorialStep].video;
            videoDisplay.GetComponent<VideoPlayer>().Play();
        }
        PlayStepAudio();
    }

    public void CheckStepCompletion()
    {
        if (tutorialSteps[TutorialStep].stepComplete)
        {
            stepNextButton.interactable = true;
        }
        else
        {
            stepNextButton.interactable = false;
        }
    }

    private void PlayStepAudio()
    {
        if (voiceSource == null) return;

        voiceSource.Stop();

        AudioClip clip = tutorialSteps[TutorialStep].stepAudio;
        if (clip == null) return;

        voiceSource.clip = clip;
        voiceSource.volume = 1f;
        voiceSource.Play();
    }
}