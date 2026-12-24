using Content.Shared.Alert;
using Content.Shared.Armor;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Popups;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server._WackyAdventure.QuantumArmor;

public sealed class QuantumArmorSystem : EntitySystem
{
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<QuantumArmorComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<QuantumArmorComponent, GotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<QuantumArmorComponent, GotUnequippedEvent>(OnUnequipped);
        SubscribeLocalEvent<QuantumArmorComponent, BeingUnequippedAttemptEvent>(OnUnequipAttempt);
        SubscribeLocalEvent<QuantumArmorComponent, ExaminedEvent>(OnExamined);

        SubscribeLocalEvent<QuantumArmorComponent, InventoryRelayedEvent<ArmorPassthroughQueryEvent>>(OnPassthroughQuery);
        SubscribeLocalEvent<QuantumArmorComponent, InventoryRelayedEvent<DamageModifyEvent>>(OnDamageModify);
    }

    private void OnInit(Entity<QuantumArmorComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Stability = ent.Comp.MaxStability;
        ent.Comp.IsDestabilized = false;
    }

    private void OnEquipped(Entity<QuantumArmorComponent> ent, ref GotEquippedEvent args)
    {
        ent.Comp.Wearer = args.Equipee;
        UpdateAlert(ent);
    }

    private void OnUnequipped(Entity<QuantumArmorComponent> ent, ref GotUnequippedEvent args)
    {
        if (ent.Comp.Wearer is { } wearer)
        {
            _alerts.ClearAlert(wearer, ent.Comp.StabilityAlert);
        }

        ent.Comp.Wearer = null;
    }

    private void OnUnequipAttempt(Entity<QuantumArmorComponent> ent, ref BeingUnequippedAttemptEvent args)
    {
        if (!ent.Comp.IsDestabilized)
            return;

        _damageable.TryChangeDamage(args.Unequipee, ent.Comp.UnequipRadiationDamage, ignoreResistances: true, origin: ent.Owner);
        _popup.PopupEntity("Дестабилизированное квантовое поле обжигает вас радиацией!", args.Unequipee, args.Unequipee, PopupType.LargeCaution);
    }

    private void OnPassthroughQuery(Entity<QuantumArmorComponent> ent, ref InventoryRelayedEvent<ArmorPassthroughQueryEvent> args)
    {
        if (ent.Comp.IsDestabilized || ent.Comp.Stability <= 0f)
            return;

        if (args.Args.Chance >= 1f)
            return;

        args.Args.Chance = 1f;

        ent.Comp.Stability = MathF.Max(0f, ent.Comp.Stability - ent.Comp.DrainPerHit);
        ent.Comp.NextRechargeTime = _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.RechargeDelay);

        if (ent.Comp.Stability <= 0f)
        {
            ent.Comp.IsDestabilized = true;
            if (ent.Comp.Wearer is { } wearer)
            {
                _popup.PopupEntity("Квантовая матрица дестабилизирована! Защита отключена!", wearer, wearer, PopupType.LargeCaution);
            }
        }

        UpdateAlert(ent);
    }

    private void OnDamageModify(Entity<QuantumArmorComponent> ent, ref InventoryRelayedEvent<DamageModifyEvent> args)
    {
        if (!ent.Comp.IsDestabilized)
            return;

        args.Args.Damage *= ent.Comp.DestabilizedDamageMultiplier;
    }

    private void OnExamined(Entity<QuantumArmorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var percent = (int) MathF.Round((ent.Comp.Stability / ent.Comp.MaxStability) * 100f);
        var status = ent.Comp.IsDestabilized ? "[color=red]ДЕСТАБИЛИЗИРОВАНА[/color]" : $"[color=cyan]{percent}%[/color]";
        args.PushMarkup($"Стабильность квантовой матрицы: {status}");
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<QuantumArmorComponent>();

        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Stability >= comp.MaxStability)
                continue;

            if (curTime < comp.NextRechargeTime)
                continue;

            comp.Stability = MathF.Min(comp.MaxStability, comp.Stability + comp.RechargeRate * frameTime);

            if (comp.IsDestabilized && comp.Stability >= comp.MaxStability)
            {
                comp.IsDestabilized = false;
                if (comp.Wearer is { } wearer)
                {
                    _popup.PopupEntity("Квантовая матрица стабилизирована!", wearer, wearer, PopupType.Medium);
                }
            }

            UpdateAlert((uid, comp));
        }
    }

    private void UpdateAlert(Entity<QuantumArmorComponent> ent)
    {
        if (ent.Comp.Wearer is not { } wearer)
            return;

        var ratio = Math.Clamp(ent.Comp.Stability / ent.Comp.MaxStability, 0f, 1f);
        var severity = (short) MathF.Round(ratio * 7f);
        _alerts.ShowAlert(wearer, ent.Comp.StabilityAlert, severity);
    }
}