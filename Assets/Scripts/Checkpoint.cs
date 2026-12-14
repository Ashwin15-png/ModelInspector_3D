using UnityEngine;

// Put on an empty child of the Model Target, placed at the centre of one peg/clip.
public class Checkpoint : MonoBehaviour
{
    public string id = "CP1";
    public float sizeMetres = 0.04f;   // width of the square cropped around the point
    public bool expectPresent = true;  // false = empty in CAD (present -> ADDITIONAL PART)
}

