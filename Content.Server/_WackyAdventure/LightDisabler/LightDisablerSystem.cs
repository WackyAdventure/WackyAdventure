using Content.Shared.GameTicking;
using Content.Shared.Light;
using Robust.Shared.GameObjects;

namespace Content.Server.LightDisablerSystem;

public sealed class LightDisablerSystem : EntitySystem
{
    [Dependency] private readonly SharedPointLightSystem _pointLightSystem = default!;
    [Dependency] private readonly EntityLookupSystem _entityLookup = default!;

    private readonly Dictionary<EntityUid, float> _originalEnergy = new();
    private readonly Dictionary<EntityUid, (float TotalPower, float MaxDecay)> _frameSuppression = new();
    private readonly HashSet<EntityUid> _nearbyBuffer = new();
    private readonly List<EntityUid> _toRestore = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _originalEnergy.Clear();
        _frameSuppression.Clear();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _frameSuppression.Clear();

        var q = EntityQueryEnumerator<LightDisablerComponent, TransformComponent>();
        while (q.MoveNext(out _, out var comp, out var xform))
        {
            _nearbyBuffer.Clear();
            _entityLookup.GetEntitiesInRange(xform.Coordinates, comp.Radius, _nearbyBuffer);

            foreach (var entity in _nearbyBuffer)
            {
                if (!_pointLightSystem.TryGetLight(entity, out var light))
                    continue;

                if (!light.Enabled)
                    continue;

                if (!_originalEnergy.ContainsKey(entity))
                    _originalEnergy[entity] = light.Energy;

                if (_frameSuppression.TryGetValue(entity, out var current))
                {
                    _frameSuppression[entity] = (
                        current.TotalPower + comp.Power,
                        MathF.Max(current.MaxDecay, comp.DecaySpeed)
                    );
                }
                else
                {
                    _frameSuppression[entity] = (comp.Power, comp.DecaySpeed);
                }
            }
        }

        if (_originalEnergy.Count == 0)
            return;

        _toRestore.Clear();

        foreach (var (entity, original) in _originalEnergy)
        {
            if (!_pointLightSystem.TryGetLight(entity, out var light))
            {
                _toRestore.Add(entity);
                continue;
            }

            if (_frameSuppression.TryGetValue(entity, out var sup))
            {
                var target = MathF.Max(0f, original - sup.TotalPower);
                var newEnergy = MathF.Max(target, light.Energy - sup.MaxDecay * frameTime);
                _pointLightSystem.SetEnergy(entity, newEnergy, light);
            }
            else
            {
                var newEnergy = MathF.Min(original, light.Energy + 2f * frameTime);
                _pointLightSystem.SetEnergy(entity, newEnergy, light);

                if (newEnergy >= original)
                    _toRestore.Add(entity);
            }
        }

        foreach (var entity in _toRestore)
        {
            _originalEnergy.Remove(entity);
        }
    }
}