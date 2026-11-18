using UnityEngine;
using UnityEngine.VFX;
public class OnDamageVFX : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [SerializeField] private VisualEffect sparkVFX;
    [SerializeField] private Health health;
    void OnEnable()  => health.OnDamaged += PlayVFX;
    void OnDisable() => health.OnDamaged -= PlayVFX;

    private void PlayVFX(DamageInfo info)
    {
        sparkVFX.Play();
    }
}
