using UnityEngine;

public class RotateToCam : MonoBehaviour
{
    public Transform cameraTransform;

    [SerializeField]private bool changeRot;

    [SerializeField]private bool X = true;
    [SerializeField]private bool y;
    [SerializeField]private bool Z;

    public void Awake()
    {
        cameraTransform = FindAnyObjectByType<Camera>().transform;
    }

    

    void Update()
    {
        if (cameraTransform != null)
        {
            if (changeRot)
            {
                if (X == true)
                {
                    // Get the camera's X rotation (pitch)
                    float cameraXRotation = cameraTransform.eulerAngles.x;

                    //Rotate to camera
                    transform.rotation = Quaternion.Euler(cameraXRotation * -1, 0f, 0f);
                }
                if (y == true)
                {
                    // Get the camera's Y rotation (yaw)
                    float cameraYRotation = cameraTransform.eulerAngles.y;

                    //Rotate to camera
                    transform.rotation = Quaternion.Euler(0f, cameraYRotation * -1, 0f);
                }
                if (Z == true)
                {
                    // Get the camera's Z rotation (roll)
                    float cameraZRotation = cameraTransform.eulerAngles.z;

                    //Rotate to camera
                    transform.rotation = Quaternion.Euler(0f, 0f, cameraZRotation * -1);
                }
            }
            else
            {
                if (X == true)
                {
                    // Get the camera's X rotation (pitch)
                    float cameraXRotation = cameraTransform.eulerAngles.x * -1;

                    //Rotate to camera
                    transform.rotation = Quaternion.Euler(cameraXRotation, 0f, 0f);
                }
                if (y == true)
                {
                    // Get the camera's Y rotation (yaw)
                    float cameraYRotation = cameraTransform.eulerAngles.y * -1;

                    //Rotate to camera
                    transform.rotation = Quaternion.Euler(0f, cameraYRotation, 0f);
                }
                if (Z == true)
                {
                    // Get the camera's Z rotation (roll)
                    float cameraZRotation = cameraTransform.eulerAngles.z * -1;

                    //Rotate to camera
                    transform.rotation = Quaternion.Euler(0f, 0f, cameraZRotation);
                }
            }
        }
    }
}
