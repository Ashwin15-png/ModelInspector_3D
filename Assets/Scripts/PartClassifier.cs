using System;
using Unity.InferenceEngine;
using UnityEngine;

// Model input: 1x3x224x224, RGB, 0..1. Output: [probMissing, probPresent].
public class PartClassifier : IDisposable
{
    readonly Worker worker;

    public PartClassifier(ModelAsset asset)
    {
        var backend = SystemInfo.supportsComputeShaders
            ? BackendType.GPUCompute : BackendType.CPU;
        worker = new Worker(ModelLoader.Load(asset), backend);
    }

    public float ProbabilityPresent(Texture2D crop)
    {
        int n = CropCapture.Size;
        Color32[] px = crop.GetPixels32();
        var data = new float[3 * n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color32 p = px[(n - 1 - y) * n + x];  // Unity rows start at the bottom
                int i = y * n + x;
                data[i] = p.r / 255f;
                data[n * n + i] = p.g / 255f;
                data[2 * n * n + i] = p.b / 255f;
            }
        using var input = new Tensor<float>(new TensorShape(1, 3, n, n), data);
        worker.Schedule(input);
        using var output = (worker.PeekOutput() as Tensor<float>).ReadbackAndClone();
        return output[0, 1];
    }

    public void Dispose() => worker.Dispose();
}
