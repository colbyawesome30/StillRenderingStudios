using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Video;

public enum TutorialAction
{
    None,
    DragWorker,
    SelectStation,
    UpgradeStation,
    SwitchWorker,
    CustomerArrived,
    StaffUnmanned,
    CleanTrash
}

public class Tutorial : MonoBehaviour
{
    [SerializeField] private float voiceGain = 3f;
    public bool tutorialComplete;
    private PlayerInfo playerInfo;
    private Timer timer;
    private CustomerSpawner spawner;
    public int TutorialStep;
    [SerializeField]private TMP_Text stepDescriptionText;
    [SerializeField]private TMP_Text stepNameText;
    [SerializeField]private Button stepNextButton;
    [SerializeField]private Button stepPreviousButton;
    [SerializeField]private RawImage videoDisplay;
    [SerializeField]private GameObject videoBorder;
    [SerializeField]private bool rememberCompletion = false;
    [SerializeField]private GameObject tutorialRoot;
    private const string CompleteKey = "TutorialComplete";

    public AudioSource audioSource;
    [SerializeField] private AudioClip buttonClick;

    [System.Serializable]
    public class StepInformation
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
        public TutorialAction completeOn;
        public float autoCompleteAfter = 0f;
        public bool spawnTutorialCustomer;
        public bool dropTutorialTrash;
    }
    [SerializeField] private AudioSource voiceSource;

    [SerializeField] public List<StepInformation> tutorialSteps = new List<StepInformation>();

    private readonly HashSet<int> enteredSteps = new HashSet<int>();
    private float stepEnterTime;
    public bool Active => !tutorialComplete && playerInfo != null && !playerInfo.TutorialComplete;

    public TutorialAction CurrentAction =>
        TutorialStep >= 0 && TutorialStep < tutorialSteps.Count
            ? tutorialSteps[TutorialStep].completeOn
            : TutorialAction.None;

    protected void Start()
    {
        spawner = Object.FindAnyObjectByType<CustomerSpawner>();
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

    private void Update()
    {
        if (!Active || tutorialSteps.Count == 0) return;

        StepInformation step = tutorialSteps[TutorialStep];
        if (step.autoCompleteAfter > 0f && !step.stepComplete &&
            Time.unscaledTime - stepEnterTime >= step.autoCompleteAfter)
        {
            step.stepComplete = true;
            CheckStepCompletion();   // player presses Next
        }
    }

    public void NotifyAction(TutorialAction action)
    {
        if (!Active || action == TutorialAction.None) return;
        if (TutorialStep >= tutorialSteps.Count) return;

        StepInformation step = tutorialSteps[TutorialStep];
        if (step.completeOn != action || step.stepComplete) return;

        step.stepComplete = true;
        NextStep();
    }

    private void EnterStep()
    {
        StepInformation step = tutorialSteps[TutorialStep];

        if (timer != null) timer.PauseTimer(step.pauseTimer);
        Time.timeScale = step.freezeGame ? 0f : 1f;
        stepEnterTime = Time.unscaledTime;
        if (enteredSteps.Add(TutorialStep) && spawner != null)
        {
            if (step.spawnTutorialCustomer) spawner.SpawnTutorialCustomer();
            if (step.dropTutorialTrash) spawner.DropTutorialTrash();
        }
    }

    public void UpdatePreviousButtonState()
    {
        stepPreviousButton.interactable = TutorialStep > 0;
    }

    public void StartTutorial()
    {
        for (int i = 0; i < tutorialSteps.Count; i++)
        {
            tutorialSteps[i].stepID = i;
        }

        enteredSteps.Clear();
        TutorialStep = 0;
        EnterStep();
        SetText();
        CheckStepCompletion();
        UpdatePreviousButtonState();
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
        if (spawner != null) spawner.ReleaseTutorialCustomer();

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
            EnterStep();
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
            EnterStep();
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
        stepNextButton.interactable = tutorialSteps[TutorialStep].stepComplete;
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