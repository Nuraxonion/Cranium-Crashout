using System;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class TrajectoryPredictor : MonoBehaviour
{
    [SerializeField, Tooltip("The marker will show where the projectile will hit")]
    Transform hitMarker;
    [SerializeField, Range(10, 100), Tooltip("The maximum number of points the LineRenderer can have , how long the Indicator Arc can be")]
    int maxPoints = 70;
    [SerializeField, Range(0.01f, 0.5f), Tooltip("The time increment used to calculate the trajectory")]
    float increment = 0.025f;
    [SerializeField, Range(1.05f, 2f), Tooltip("The raycast overlap between points in the trajectory, this is a multiplier of the length between points. 2 = twice as long")]
    float rayOverlap = 1.1f;
    private LineRenderer trajectoryLine;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (trajectoryLine == null)
            trajectoryLine = GetComponent<LineRenderer>();
        
    }
    
    
  

    public void PredictTrajectory(ProjectileProperties projectiles)
    {
        Vector3 velocity = projectiles.initialSpeed / projectiles.mass * projectiles.direction;
        Vector3 position = projectiles.initialPosition;
        Vector3 nextPosition;
        
        float overlap;
        
        UpdateLineRender(maxPoints, (0, position));
        
        for (int i = 1; i < maxPoints; i++)
        {
            // Estimate  velocity and update next predicted position
            velocity = CalculateNewVelocity(velocity, projectiles.LinearDamping, increment);
            nextPosition = position + velocity * increment;
            
            // Overlap our rays by small margin to ensure we never miss a surface
            overlap = Vector3.Distance(position, nextPosition) * rayOverlap;
            
            if (Physics.Raycast(position, velocity.normalized, out RaycastHit hit, overlap))
            {
                UpdateLineRender(i, (i - 1, hit.point));
                break;
            }
            //If nothing hit , continue rendering arc
            position = nextPosition;
            UpdateLineRender(maxPoints, (i, position));
        }
      
    }

    private Vector3 CalculateNewVelocity(Vector3 velocity, float LinearDamping, float increment)
    {
        velocity += Physics.gravity * increment;
        velocity *= Mathf.Clamp01(1f - LinearDamping * increment);
        return velocity;
    }

    private void UpdateLineRender(int count, (int point, Vector3 pos) pointPos)
    {
        trajectoryLine.positionCount = count;
        trajectoryLine.SetPosition(pointPos.point, pointPos.pos);
    }
    public void SetTrajectoryVisible(bool visible)
    {
        trajectoryLine.enabled = visible;
        //hitMarker.gameObject.SetActive(visible);
    }   

  
}
