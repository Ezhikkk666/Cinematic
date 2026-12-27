using UnityEngine;
using UnityEngine.Playables;
using Unity.Cinemachine;

public class DollyMove : MonoBehaviour
{
    public PlayableDirector director;
    public CinemachineSplineDolly dolly;

    void Update()
    {
        dolly.CameraPosition = Mathf.Clamp01((float)director.time / 9f);
    }
}
