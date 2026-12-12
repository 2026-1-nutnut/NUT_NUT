using UnityEngine;

// Gentle leaf fragments above the outdoor player; the original tree asset stays untouched.
[DisallowMultipleComponent]
public sealed class TownFallingLeaves : MonoBehaviour
{
    [SerializeField] private Mesh leafMesh;
    [SerializeField] private Mesh[] leafVariants;
    [SerializeField] private Material leafMaterial;
    [SerializeField, Min(0f)] private float leavesPerSecond = 5f;

    private ParticleSystem particles;
    private Transform player;
    private NestRoomController nest;
    private TownCardHall cardHall;

    private void Awake()
    {
        if (leafMesh == null || leafMaterial == null)
        {
            Debug.LogWarning("[TownFallingLeaves] Leaf mesh or material is missing.", this);
            enabled = false;
            return;
        }

        var playerController = FindFirstObjectByType<PlayerController>();
        if (playerController != null) player = playerController.transform;
        nest = FindFirstObjectByType<NestRoomController>();
        cardHall = FindFirstObjectByType<TownCardHall>();
        particles = gameObject.AddComponent<ParticleSystem>();

        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 128;

        var emission = particles.emission;
        emission.rateOverTime = leavesPerSecond;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(12f, 0.1f, 12f);
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.65f);
        velocity.y = new ParticleSystem.MinMaxCurve(-1.25f, -0.85f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.45f);
        var wind = particles.forceOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        var rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.separateAxes = true;
        rotation.x = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
        rotation.y = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
        rotation.z = new ParticleSystem.MinMaxCurve(-1.1f, 1.1f);

        var renderer = GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        if (leafVariants != null && leafVariants.Length > 0)
            renderer.SetMeshes(leafVariants);
        else
            renderer.mesh = leafMesh;
        renderer.sharedMaterial = leafMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    internal void EmitShake(Vector3 branch)
    {
        if (particles == null) return;
        for (int i = 0; i < 7; i++)
        {
            Vector2 spread = Random.insideUnitCircle * 0.5f;
            particles.Emit(new ParticleSystem.EmitParams {
                position = branch + new Vector3(spread.x, Random.Range(-0.1f, 0.15f), spread.y),
                velocity = new Vector3(spread.x, 0.1f, spread.y),
                startLifetime = Random.Range(0.8f, 1.6f)
            }, 1);
        }
    }

    private void LateUpdate()
    {
        if (particles == null) return;
        if (player == null)
        {
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller != null) player = controller.transform;
        }
        // 둥지 안과 카지노 건물 안에서는 낙엽이 떨어지지 않는다.
        bool outdoors = player != null && (nest == null || !nest.IsInsideNest) && (cardHall == null || !cardHall.IsPlayerInside);
        if (!outdoors)
        {
            if (particles.isPlaying) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return;
        }

        transform.position = player.position + Vector3.up * 6f;
        // Match the two crossing waves in MeadowWind.hlsl after the crown bends.
        Vector3 p = player.position;
        float t = Time.time - .94f;
        float crest = Mathf.Sin(.44f * p.x + .21f * p.z - 1.72f * t +
                                1.45f * Mathf.Sin(-.12f * p.x + .20f * p.z - .32f * t));
        var force = particles.forceOverLifetime;
        force.x = .076f * crest;
        force.z = .036f * crest;
        if (!particles.isPlaying) particles.Play();
    }
}
