using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DialogueManager : MonoBehaviour
{
    [Serializable]
    public class DialogueLine
    {
        public Sprite managerSprite;
        [TextArea(2, 5)] public string text;
    }

    [Serializable]
    public class DialogueSequence
    {
        public string name;
        public bool playOnce = true;
        public List<DialogueLine> lines = new List<DialogueLine>();
    }

    [Serializable]
    public struct WaveTrigger
    {
        public int waveIndex;
        public int sequenceIndex;
    }

    [SerializeField] private GameObject dialogueRoot;
    [SerializeField] private RectTransform managerRect;
    [SerializeField] private Image managerImage;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Button nextButton;
    [SerializeField] private Vector2 slideOffset = new Vector2(-1500f, 0f);
    [SerializeField] private float slideDuration = 0.4f;
    public List<DialogueSequence> sequences = new List<DialogueSequence>();
    [SerializeField] private List<WaveTrigger> waveTriggers = new List<WaveTrigger>();
    [SerializeField] private bool playOnStart = false;
    [SerializeField] private int startSequenceIndex = 0;
    [SerializeField] private float startDelay = 0.2f;
    public static bool IsOpen { get; private set; }
    private static bool startPending;
    public static bool Blocking => IsOpen || startPending;
    private DialogueSequence current;
    private int lineIndex;
    private bool busy;
    private float previousTimeScale = 1f;
    private Action onFinished;
    private Vector2 shownPos;
    private Vector2 hiddenPos;
    private Timer timer;
    private Tutorial tutorial;
    private PlayerInfo playerInfo;
    private CustomerSpawner spawner;
    //On awake setup dialogue manager
    private void Awake()
    {
        if (managerRect != null)
        {
            shownPos = managerRect.anchoredPosition;
            hiddenPos = shownPos + slideOffset;
        }
        if (nextButton != null) nextButton.onClick.AddListener(OnNext);
        if (dialogueRoot != null) dialogueRoot.SetActive(false);
        IsOpen = false;
        startPending = playOnStart;
    }
    //Find the references to manager
    private void Start()
    {
        timer = FindAnyObjectByType<Timer>();
        tutorial = FindAnyObjectByType<Tutorial>();
        playerInfo = FindAnyObjectByType<PlayerInfo>();
        spawner = FindAnyObjectByType<CustomerSpawner>();
        if (spawner != null) spawner.WaveStarted += OnWaveStarted;
        if (playOnStart) StartCoroutine(PlayOnStartRoutine());
    }
    //On start play dialogue
    private IEnumerator PlayOnStartRoutine()
    {
        yield return null;

        if (startDelay > 0f) yield return new WaitForSecondsRealtime(startDelay);

        bool started = false;
        if (startSequenceIndex >= 0 && startSequenceIndex < sequences.Count)
            started = Play(sequences[startSequenceIndex], () => startPending = false, true);

        if (!started) startPending = false;
    }
    private void OnDestroy()
    {
        if (spawner != null) spawner.WaveStarted -= OnWaveStarted;
        if (IsOpen){IsOpen = false; Time.timeScale = previousTimeScale;}
    }
    private void OnWaveStarted(int wave){foreach (WaveTrigger trigger in waveTriggers){if (trigger.waveIndex == wave) PlaySequence(trigger.sequenceIndex);}}
    public void PlaySequence(int index){if (index < 0 || index >= sequences.Count) return; Play(sequences[index]);}
    private static readonly HashSet<string> playedSequences = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics(){playedSequences.Clear(); IsOpen = false; startPending = false;}
    //pause the cutscene and play the dialoguue
    public bool Play(DialogueSequence sequence, Action finished = null, bool force = false)
    {
        if (IsOpen || sequence == null || sequence.lines.Count == 0) return false;
        if (!force && tutorial != null && tutorial.Active) return false;
        if (playerInfo != null && playerInfo.gameEnd) return false;

        string key = string.IsNullOrEmpty(sequence.name) ? sequences.IndexOf(sequence).ToString() : sequence.name;
        if (sequence.playOnce && playedSequences.Contains(key)){return false;}
        playedSequences.Add(key);
        current = sequence;
        onFinished = finished;
        lineIndex = 0;
        IsOpen = true;
        Pause();
        dialogueRoot.SetActive(true);
        ShowLine(0);
        StartCoroutine(SlideIn());
        return true;
    }
    //Play next sequence in dialogue
    private void OnNext()
    {
        if (!IsOpen || busy) return;

        lineIndex++;
        if (lineIndex >= current.lines.Count){StartCoroutine(SlideOutAndClose());}
        else{ShowLine(lineIndex);}
    }
    //Show the dialogue
    private void ShowLine(int index)
    {
        DialogueLine line = current.lines[index];
        if (managerImage != null)
        {
            managerImage.sprite = line.managerSprite;
            managerImage.enabled = line.managerSprite != null;
        }
        if (dialogueText != null) dialogueText.text = line.text;
    }
    //Slide in to the the scene
    private IEnumerator SlideIn()
    {
        busy = true;
        managerRect.anchoredPosition = hiddenPos;
        yield return Slide(hiddenPos, shownPos);
        busy = false;
    }
    //On end resume the game and slide out the manager
    private IEnumerator SlideOutAndClose()
    {
        busy = true;
        yield return Slide(shownPos, hiddenPos);
        dialogueRoot.SetActive(false);
        busy = false;
        IsOpen = false;
        Resume();
        Action done = onFinished;
        onFinished = null;
        done?.Invoke();
    }
    //Slide manager
    private IEnumerator Slide(Vector2 from, Vector2 to)
    {
        float time = 0f;
        while (time < slideDuration)
        {
            time += Time.unscaledDeltaTime;
            float currentSlide = Mathf.Clamp01(time / slideDuration);
            currentSlide = 1f - Mathf.Pow(1f - currentSlide, 3f);
            managerRect.anchoredPosition = Vector2.LerpUnclamped(from, to, currentSlide);
            yield return null;
        }
        managerRect.anchoredPosition = to;
    }
    //Pause game
    private void Pause()
    {
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        if (timer != null) timer.PauseTimer(true);
    }
    //Resume game
    private void Resume()
    {
        Time.timeScale = previousTimeScale;
        bool tutorialRunning = tutorial != null && tutorial.Active;
        if (timer != null && !tutorialRunning) timer.PauseTimer(false);
    }

    private void Update(){if (IsOpen && Time.timeScale != 0f) Time.timeScale = 0f;}
}