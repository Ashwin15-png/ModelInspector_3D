using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.InferenceEngine;
using UnityEngine;
using Vuforia;

public class InspectionController : MonoBehaviour
{
    public ObserverBehaviour modelTarget;  // drag the Model Target here
    public GameObject overlay;             // ghost CAD model (child of the target)
    public ModelAsset model;               // part.onnx (leave empty while collecting)
    public Checkpoint[] checkpoints;
    public string partId = "BRACKET-001";

    PartClassifier ai;
    readonly Dictionary<string, ResultRow> results = new Dictionary<string, ResultRow>();
    ResultRow pending;
    int index;
    bool hideUi, busy, liveTracking;
    string message = "Point the camera at the part";
    Texture2D bgTex;
    GUIStyle boxStyle, btnStyle;

    void Start()
    {
        if (model != null) ai = new PartClassifier(model);
        if (VuforiaBehaviour.Instance != null) VuforiaBehaviour.Instance.enabled = false;
    }

    void OnDestroy()
    {
        VuforiaApplication.Instance.OnVuforiaStarted -= EnableVuforiaBehaviour;
        ai?.Dispose();
        if (bgTex != null) Destroy(bgTex);
    }

    void StartLiveTracking()
    {
        liveTracking = true;
        if (!VuforiaApplication.Instance.IsInitialized)
        {
            VuforiaApplication.Instance.OnVuforiaStarted += EnableVuforiaBehaviour;
            VuforiaApplication.Instance.Initialize();
        }
        else
        {
            EnableVuforiaBehaviour();
        }
    }

    void EnableVuforiaBehaviour()
    {
        VuforiaApplication.Instance.OnVuforiaStarted -= EnableVuforiaBehaviour;
        if (VuforiaBehaviour.Instance != null) VuforiaBehaviour.Instance.enabled = true;
    }

    void EnsureStyles()
    {
        if (bgTex == null)
        {
            bgTex = new Texture2D(1, 1);
            bgTex.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.85f));
            bgTex.Apply();
        }
        if (boxStyle == null)
        {
            boxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 15,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            boxStyle.normal.textColor = Color.white;
            boxStyle.normal.background = bgTex;
        }
        if (btnStyle == null)
        {
            btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                wordWrap = true
            };
        }
    }

    bool Tracked => liveTracking && modelTarget.TargetStatus.Status == Status.TRACKED;

    void OnGUI()
    {
        if (hideUi) return;
        EnsureStyles();
        float k = Screen.height / 800f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1));
        float w = Screen.width / k;

        if (!liveTracking)
        {
            float panelW = Mathf.Min(w - 30f, 340f);
            float px = (w - panelW) * 0.5f;
            GUI.Box(new Rect(px, 20f, panelW, 90f),
                $"3D Model Inspector ({partId})\nCamera paused. Tap below to begin.", boxStyle);
            if (GUI.Button(new Rect(px, 125f, panelW, 74f), "Start Live Tracking", btnStyle))
                StartLiveTracking();
            return;
        }

        Checkpoint cp = checkpoints[index];
        GUI.Box(new Rect(10, 10, w - 20, 82),
            $"{cp.id} ({index + 1}/{checkpoints.Length})   " +
            $"{(Tracked ? "TRACKING" : "NOT TRACKING")}\n{message}", boxStyle);

        if (Tracked)
        {
            Vector3 p = Camera.main.WorldToScreenPoint(cp.transform.position);
            if (p.z > 0)
                GUI.Box(new Rect(p.x / k - 30, (Screen.height - p.y) / k - 30, 60, 60), cp.id, boxStyle);
        }

        float gap = 8f;
        float bw3 = (w - 20f - 2f * gap) / 3f;
        float bw4 = (w - 20f - 3f * gap) / 4f;

        GUI.enabled = !busy && pending != null;
        if (GUI.Button(new Rect(10f, 638f, bw3, 68f), "Confirm\nPASS", btnStyle)) Confirm("PASS");
        if (GUI.Button(new Rect(10f + bw3 + gap, 638f, bw3, 68f), "Confirm\nFAIL", btnStyle)) Confirm("FAIL");
        GUI.enabled = !busy && results.Count > 0;
        if (GUI.Button(new Rect(10f + 2f * (bw3 + gap), 638f, bw3, 68f), "Make\nreport", btnStyle)) MakeReport();

        GUI.enabled = !busy;
        if (GUI.Button(new Rect(10f, 716f, bw4, 68f), "Next\npoint", btnStyle))
        {
            index = (index + 1) % checkpoints.Length;
            pending = null;
            message = "";
        }
        GUI.enabled = !busy && Tracked;
        if (GUI.Button(new Rect(10f + bw4 + gap, 716f, bw4, 68f), "AI\ncheck", btnStyle)) StartCoroutine(Run(null));
        if (GUI.Button(new Rect(10f + 2f * (bw4 + gap), 716f, bw4, 68f), "Save\nPRESENT", btnStyle)) StartCoroutine(Run("present"));
        if (GUI.Button(new Rect(10f + 3f * (bw4 + gap), 716f, bw4, 68f), "Save\nMISSING", btnStyle)) StartCoroutine(Run("missing"));
        GUI.enabled = true;
    }

    // label == null runs the AI; otherwise the crop is saved as training data.
    IEnumerator Run(string label)
    {
        busy = true;
        Checkpoint cp = checkpoints[index];
        float sum = 0;
        Texture2D crop = null;
        int frames = label == null ? 3 : 1;
        for (int f = 0; f < frames; f++)
        {
            hideUi = true;
            overlay.SetActive(false);          // the AI must see only the real part
            yield return null;
            yield return new WaitForEndOfFrame();
            if (crop != null) Destroy(crop);
            crop = Tracked ? CropCapture.Grab(Camera.main, cp) : null;
            overlay.SetActive(true);
            hideUi = false;
            if (crop == null) break;
            if (label == null && ai != null) sum += ai.ProbabilityPresent(crop);
        }
        busy = false;

        if (crop == null) { message = "Move closer and keep the point on screen"; yield break; }

        if (label != null)
        {
            string dir = Path.Combine(Application.persistentDataPath, "data", label);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir,
                $"{cp.id}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png"), crop.EncodeToPNG());
            message = $"Saved {label}: {Directory.GetFiles(dir).Length} images";
        }
        else if (ai == null) message = "No model assigned";
        else
        {
            float prob = sum / frames;
            string verdict = prob > 0.9f ? (cp.expectPresent ? "OK" : "ADDITIONAL PART")
                           : prob < 0.1f ? (cp.expectPresent ? "NOT PRESENT" : "OK")
                           : "UNSURE";
            message = $"AI: {verdict} ({prob:0.00}). Confirm PASS or FAIL.";
            pending = new ResultRow {
                id = cp.id, score = prob, verdict = verdict,
                time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                jpg = crop.EncodeToJPG(90) };
        }
        Destroy(crop);
    }

    void Confirm(string decision)
    {
        pending.verdict = $"{decision} by operator (AI said {pending.verdict})";
        results[pending.id] = pending;
        pending = null;
        message = $"Recorded. {results.Count}/{checkpoints.Length} points done.";
    }

    void MakeReport()
    {
        string path = Path.Combine(Application.persistentDataPath,
            $"report_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        PdfReport.Save(path, partId, new List<ResultRow>(results.Values));
        message = results.Count < checkpoints.Length
            ? $"INCOMPLETE report saved: {Path.GetFileName(path)}"
            : $"Report saved: {Path.GetFileName(path)}";
    }
}
