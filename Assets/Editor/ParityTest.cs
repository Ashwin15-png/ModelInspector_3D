using System;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

public static class ParityTest
{
    [MenuItem("Tools/Run AI Parity Test")]
    public static void Run()
    {
        var model = AssetDatabase.LoadAssetAtPath<ModelAsset>("Assets/Models/part.onnx");
        if (model == null)
        {
            Debug.LogError("ParityTest: Assets/Models/part.onnx not found.");
            return;
        }

        string tsvPath = @"D:\ARVR Scanner\AI_Training\parity_20.tsv";
        string outPath = @"D:\ARVR Scanner\AI_Training\parity_results.txt";
        string[] lines = File.ReadAllLines(tsvPath);

        var sb = new StringBuilder();
        float maxDiff = 0f;
        using (var ai = new PartClassifier(model))
        {
            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split('\t');
                string cls = parts[0];
                string name = parts[1];
                string imgPath = parts[2];
                float pyProb = float.Parse(parts[3], CultureInfo.InvariantCulture);

                var tex = new Texture2D(224, 224, TextureFormat.RGB24, false);
                tex.LoadImage(File.ReadAllBytes(imgPath));
                float unityProb = ai.ProbabilityPresent(tex);
                UnityEngine.Object.DestroyImmediate(tex);

                float diff = Mathf.Abs(unityProb - pyProb);
                if (diff > maxDiff) maxDiff = diff;
                string row = $"{cls,-7} {name,-30} py={pyProb:0.0000} unity={unityProb:0.0000} diff={diff:0.0000}";
                sb.AppendLine(row);
            }
        }
        sb.AppendLine($"Max |unity - python| = {maxDiff:0.0000}");
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("ParityTest complete:\n" + sb.ToString());
    }
}

