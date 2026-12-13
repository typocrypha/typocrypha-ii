using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(SpellFxManager))]
[RequireComponent(typeof(SpellRestrictions))]
public class SpellManager : MonoBehaviour
{
    private const float delayBetweenTargets = 0.1f;
    private const float runLogTime = 0.5f;
    public static SpellManager instance;
    private static readonly WaitForSeconds logDelayYielder = new WaitForSeconds(0.25f);
    private static readonly WaitForSeconds runDelayYielder = new WaitForSeconds(0.35f);
    public SpellWord counterWord;
    public event Action OnAfterCastResolved;
    public event Action<Caster, Battlefield.Position> OnBeforeSpellTravelFx;
    [SerializeField] private SpellWord runWord;
    [SerializeField] private SpellWord runAllWord;
    [SerializeField] private FMODUnity.EventReference runSfx;

    [Header("Interactive Popups")]
    [SerializeField] private InteractivePopup critPopup;
    [SerializeField] private CastPopup castPopup;
    [SerializeField] private InteractivePopup decodePopup;

    /// <summary> Singleton implementation </summary>
    private void Awake()
    {
        if (instance == null)
            instance = this;
        else
            Destroy(gameObject);
    }

    /// <summary> 
    /// Cast the spell's effect with a given caster at a given target position 
    /// Returns the cast coroutine (in case the end of casting must be waited on)
    /// </summary>
    public Coroutine Cast(Spell spell, Caster caster, Battlefield.Position target, string castMessage = null, bool isTopLevel = true)
    {
        return StartCoroutine(CastCR(spell, caster, target, castMessage, isTopLevel, null));
    }

    /// <summary> 
    /// Cast the spell's effect with a given caster at a given target position, and then Cancels 
    /// Returns the case coroutine (in case the end of casting must be waited on)
    /// </summary>
    public Coroutine CastAndCounter(Spell spell, Caster caster, Battlefield.Position target, string castMessage = null, bool isTopLevel = true)
    {
        return StartCoroutine(CastCR(spell, caster, target, castMessage, isTopLevel, Battlefield.instance.GetCaster(target)));
    }

    /// <summary> Modify the root words by the modifiers and return the modified roots </summary>
    public List<RootWord> Modify(Spell spell)
    {
        var roots = new List<RootWord>(spell.Count);
        var cloneWords = new List<SpellWord>(spell.Count);
        foreach(var word in spell)
        {
            cloneWords.Add(word.Clone());
        }
        for (int i = 0; i < cloneWords.Count; ++i)
        {
            if(cloneWords[i] is ModifierWord mod)
            {
                mod.Modify(cloneWords, i);
            }
            else if(cloneWords[i] is RootWord root)
            {
                roots.Add(root);
            }
        }
        return roots;
    }
    /// <summary> Cast the spell effects and play the associated fx</summary>
    private IEnumerator CastCR(Spell spell, Caster caster, Battlefield.Position target, string castMessage, bool isTopLevel, Caster counterTarget)
    {
        // BattleDim : Dim everyone except caster
        BattleDimmer.instance.DimCasters(Battlefield.instance.Casters, caster);
        BattleDimmer.instance.UndimCaster(caster);
        // Hide caster's UI
        caster.ShowUI(false);

        // If the spell is restricted, break and do not cast
        if (SpellRestrictions.instance.IsRestricted(spell, caster, target, true))
        {
            if (SpellFxManager.instance.HasMessages)
            {
                yield return logDelayYielder;
                yield return SpellFxManager.instance.PlayMessages();
            }
            yield break;
        }
        if((!caster.IsPlayer || !isTopLevel) && !string.IsNullOrEmpty(castMessage))
        {
            SpellFxManager.instance.LogMessage(castMessage, spell.Icon);
            if (SpellFxManager.instance.HasMessages)
            {
                yield return SpellFxManager.instance.PlayMessages();
            }
        }
        var roots = Modify(spell);
        var specialMod = Damage.SpecialModifier.None;
        // Badge abilities (player caster)
        if (caster.IsPlayer)
        {
            if (CanCrit(roots) && caster.HasActiveAbilities(Caster.ActiveAbilities.Critical) && BadgeEffectCritical.RollForCritical(caster))
            {
                IEnumerator OnCritPopupComplete(bool popupSuccess)
                {
                    if (popupSuccess)
                    {
                        specialMod = Damage.SpecialModifier.Critical;
                    }
                    return null;
                }
                LogInteractivePopup(critPopup, "Critical Chance!", "CRITICAL", 5, OnCritPopupComplete);
            }
            if (PlayerDataManager.Equipment.TryGetEquippedBadgeEffect<BadgeEffectCombo>(out var comboEffect) && comboEffect.CanFollowUp(caster))
            {
                int comboDepth = 1;
                IEnumerator OnComboPopupComplete(bool popupSuccess)
                {
                    if (popupSuccess && caster is Player player)
                    {
                        roots.AddRange(Modify(castPopup.Spell));
                        if (comboEffect.CanFollowUp(caster))
                        {
                            LogInteractivePopup(castPopup, $"Combo Spell x{++comboDepth}!", string.Empty, Mathf.Max(6f / comboDepth, 0.1f), OnComboPopupComplete);
                            if (HasPrompts)
                            {
                                return PlayPrompts();
                            }
                        }
                    }
                    return null;
                }
                LogInteractivePopup(castPopup, "Combo Spell!", string.Empty, 5, OnComboPopupComplete);
            }
            if (HasPrompts)
            {
                yield return StartCoroutine(PlayPrompts());
            }
        }
        // Badge abilities (hostile caster)
        if (caster.CasterState == Caster.State.Hostile)
        {
            if (CanBlock(roots) && PlayerDataManager.Equipment.TryGetEquippedBadgeEffect<BadgeEffectCritBlock>(out var critBlockEffect) && critBlockEffect.RollForCritical(Battlefield.instance.Player))
            {
                IEnumerator OnBlockPopupComplete(bool popupSuccess)
                {
                    if (popupSuccess)
                    {
                        specialMod = Damage.SpecialModifier.CritBlock;
                    }
                    return null;
                }
                LogInteractivePopup(critPopup, "Block Chance!", "BLOCK", 5, OnBlockPopupComplete);
                yield return StartCoroutine(PlayPrompts());
            }
        }
        var casterSpace = Battlefield.instance.GetSpaceScreenSpace(caster.FieldPos);
        bool hitTarget = false;
        var targets = new List<Battlefield.Position>(6);
        int runTargets = 0;
        for (int rootIndex = 0; rootIndex < roots.Count; rootIndex++)
        {
            var root = roots[rootIndex];
            var spellData = new RootCastData(spell, roots, rootIndex);
            var rootResults = new RootCastResults();
            // Play Travel Fx
            OnBeforeSpellTravelFx?.Invoke(caster, target);
            var travelCr = SpellFxManager.instance.PlayTravelFX(root, caster, target);
            if(travelCr != null)
            {
                yield return travelCr;
            }
            // Apply Spell Effects
            foreach (var effect in root.effects)
            {
                // Get the effect's targets
                targets.Clear();
                targets.AddRange(effect.pattern.Target(caster.FieldPos, target));
                // BattleDim: undim all targets
                BattleDimmer.instance.UndimCastersAtPositions(targets);
                // Log the effect of each effect
                var effectResults = new List<CastResults>();
                int completedEffects = 0;
                int numEffects = 0;
                bool runEffect = effect is RunEffect;
                if (runEffect)
                {
                    AudioManager.instance.PlaySFX(runSfx);
                }
                void OnEffectComplete()
                {
                    completedEffects++;
                }
                for (int targetIndex = 0; targetIndex < targets.Count; targetIndex++)
                {
                    // Wait for delay between targets if applicable
                    if (targetIndex > 0 && !runEffect)
                    {
                        yield return new WaitForSeconds(delayBetweenTargets);
                    }
                    Battlefield.Position t = targets[targetIndex];
                    var targetCaster = Battlefield.instance.GetCaster(t);
                    var targetSpace = Battlefield.instance.GetSpaceScreenSpace(t);
                    if (targetCaster == null || targetCaster.IsDeadOrFled)
                    {
                        caster.OnNoTargetHit?.Invoke(t);
                        float time = SpellFxManager.instance.NoTargetFx(targetSpace);
                        IEnumerator WaitForNoTargetCR()
                        {
                            yield return new WaitForSeconds(time);
                            OnEffectComplete();
                        }
                        ++numEffects;
                        StartCoroutine(WaitForNoTargetCR());
                    }
                    else
                    {
                        hitTarget = true;
                        if (runEffect)
                        {
                            runTargets++;
                        }
                        if(targetCaster.Protector != null)
                        {
                            targetCaster = targetCaster.Protector;
                        }
                        var damageMod = new Damage.DamageModifier() { specialModifier = specialMod };
                        // Apply the rule effect if necessary
                        Rule.ActiveRule?.ApplyToEffect(effect, caster, targetCaster);
                        // Apply OnCast Callbacks
                        caster.OnBeforeSpellEffectCast?.Invoke(effect, caster, targetCaster, damageMod);
                        // Cast the effect
                        var castResults = effect.Cast(caster, targetCaster, spellData, damageMod, rootResults);
                        // If the results are null, the effect is a NOP
                        if (castResults == null)
                            continue;
                        // Apply OnHit Callbacks (Updates AI)
                        targetCaster.OnAfterHitResolved?.Invoke(effect, caster, targetCaster, spellData, castResults);
                        caster.OnAfterSpellEffectCast?.Invoke(effect, caster, targetCaster, spellData, castResults);
                        // Play Effects
                        if(root.leftMod != null)
                        {
                            castResults.ImpactFx.Insert(0, root.leftMod.impactFx);
                        }
                        if(root.rightMod != null)
                        {
                            castResults.ImpactFx.Add(root.rightMod.impactFx);
                        }
                        ++numEffects;
                        SpellFxManager.instance.Play(castResults, root, targetSpace, casterSpace, OnEffectComplete);
                        // Log the results of this target
                        effectResults.Add(castResults);
                    }
                }
                // Wait for all of the animations to finish
                if(completedEffects < numEffects)
                {
                    bool AllEffectsComplete() => completedEffects >= numEffects;
                    yield return new WaitUntil(AllEffectsComplete);
                }
                // Apply callbacks after the effect is finished
                caster.OnAfterSpellEffectResolved?.Invoke(spell, caster, hitTarget);
                while (HasDelays)
                {
                    yield return StartCoroutine(delayRequests.Dequeue());
                }
                if (HasPrompts)
                {
                    yield return PlayPrompts();
                }
                if (SpellFxManager.instance.HasMessages)
                {
                    yield return logDelayYielder;
                    yield return SpellFxManager.instance.PlayMessages();
                }
                if (HasInterrupts)
                {
                    yield return StartCoroutine(ProcessInterrupts());
                }
                // Log the effects of this effect
                rootResults.Add(effectResults);
            }
            TIPSManager.Instance.UnlockEntryIfApplicable(root.TIPsEntryId);
        }
        if(runTargets > 0)
        {
            if (runTargets > 1)
            {
                SpellFxManager.instance.LogMessage($"{caster.DisplayName} and crew ran away!", spell.Icon);
            }
            else
            {
                SpellFxManager.instance.LogMessage($"{caster.DisplayName} ran away!", spell.Icon, runLogTime);
            }
            yield return runDelayYielder;
            yield return SpellFxManager.instance.PlayMessages();
        }
        if (HasPrompts)
        {
            yield return StartCoroutine(PlayPrompts());
        }
        Counter(roots, caster, counterTarget);
        // Apply callbacks after the whole cast is finished
        caster.OnAfterCastResolved?.Invoke(spell, caster, hitTarget);
        if (SpellCooldownManager.instance.Overheated)
        {
            SpellCooldownManager.instance.DoOverheat();
        }
        OnAfterCastResolved?.Invoke();
    }

    private bool CanCrit(List<RootWord> roots)
    {
        foreach (var root in roots)
        {
            foreach(var effect in root.effects)
            {
                if (effect.CanCrit)
                    return true;
            }
        }
        return false;
    }

    private bool CanBlock(List<RootWord> roots)
    {
        foreach (var root in roots)
        {
            if (!root.blockable)
                return false;
        }
        return true;
    }

    private void Counter(IReadOnlyList<SpellWord> counterWords, Caster caster, Caster counterTarget)
    {
        if (counterTarget == null || counterTarget.Spell == null || counterTarget.Stunned || counterTarget == caster)
        {
            return;
        }
        var remainingWords = new List<SpellWord>(counterTarget.Spell.Count);
        int remainingRoots = 0;
        foreach (var word in counterTarget.Spell)
        {
            if (ContainsWord(counterWords, word))
            {
                continue; // Countered word
            }
            remainingWords.Add(word);
            if (word is RootWord)
            {
                ++remainingRoots;
            }
        }
        // No words were countered, continue to next target
        if (remainingWords.Count == counterTarget.Spell.Count)
            return;
        // Full counter (no remaining roots)
        bool fullCounter = remainingRoots <= 0;
        if (fullCounter)
        {
            counterTarget.Spell = new Spell(counterWord);
        }
        else // Partial counter
        {
            counterTarget.Spell = new Spell(remainingWords);
        }
        SpellFxManager.instance.CounterFx(counterTarget.FieldPos);
        counterTarget.OnCountered?.Invoke(counterTarget, fullCounter);
        caster.OnCounterOther?.Invoke(caster, counterTarget, fullCounter);
    }

    private bool ContainsWord(IReadOnlyList<SpellWord> words, SpellWord word)
    {
        foreach(var spellWord in words)
        {
            if (spellWord.Key == word.Key)
                return true;
        }
        return false;
    }

    private readonly Queue<IEnumerator> delayRequests = new Queue<IEnumerator>();

    public void LogDelay(IEnumerator delay)
    {
        delayRequests.Enqueue(delay);
    }

    public bool HasDelays => delayRequests.Count > 0;

    public void LogInterruptCast(Spell spell, Caster caster, Battlefield.Position target, string messageOverride = null)
    {
        interrupts.Enqueue(new InterruptData(spell, caster, target, messageOverride, false));
    }

    private IEnumerator ProcessInterrupts()
    {
        while (HasInterrupts)
        {
            var interrupt = interrupts.Dequeue();
            if (interrupt.caster == null || interrupt.caster.IsDeadOrFled)
                continue;
            if (interrupt.canCounter)
            {
                yield return CastAndCounter(interrupt.spell, interrupt.caster, interrupt.target, interrupt.msgOverride, false);
            }
            else
            {
                yield return Cast(interrupt.spell, interrupt.caster, interrupt.target, interrupt.msgOverride, false);
            }
        }
    }

    public bool HasInterrupts => interrupts.Count > 0;

    public void LogInteractivePopup(InteractivePopup popup, string title, string prompt, float time, Func<bool, IEnumerator> onComplete = null)
    {
        popupRequests.Enqueue(new PopupData() { popup = popup, title = title, prompt = prompt, time = time, onComplete = onComplete });
    }

    public void LogPromptPopup(string title, string prompt, float time, Func<bool, IEnumerator> onComplete = null)
    {
        popupRequests.Enqueue(new PopupData() { popup = critPopup, title = title, prompt = prompt, time = time, onComplete = onComplete });
    }

    public void LogDecodePopup(string title, string prompt, float time, Func<bool, IEnumerator> onComplete = null)
    {
        LogInteractivePopup(decodePopup, title, prompt, time, onComplete);
    }

    private IEnumerator PlayPrompts()
    {
        while(HasPrompts)
        {
            var req = popupRequests.Dequeue();
            var popup = req.popup;
            if (popup == null)
                continue;
            yield return popup.Show(req.title, req.prompt, req.time);
            var nextAction = req.onComplete?.Invoke(popup.LastPromptSuccess);
            if(nextAction != null)
            {
                yield return StartCoroutine(nextAction);
            }
        }
    }

    private bool HasPrompts => popupRequests.Count > 0;

    private readonly Queue<PopupData> popupRequests = new Queue<PopupData>();
    private class PopupData
    {
        public string title;
        public string prompt;
        public float time;
        public InteractivePopup popup;
        public Func<bool, IEnumerator> onComplete;
    }

    private readonly Queue<InterruptData> interrupts = new Queue<InterruptData>();
    private class InterruptData
    {
        public Spell spell;
        public Caster caster;
        public Battlefield.Position target;
        public string msgOverride;
        public bool canCounter;

        public InterruptData(Spell spell, Caster caster, Battlefield.Position target, string msgOverride, bool canCounter)
        {
            this.spell = spell;
            this.caster = caster;
            this.target = target;
            this.msgOverride = msgOverride;
            this.canCounter = canCounter;
        }
    }
}

/// <summary>
/// A class to store the results of the effects of an entire root
/// </summary>
public class RootCastResults : List<List<CastResults>>
{
    public List<CastResults> LastEffect => this[Count - 1];
}

public class RootCastData
{
    public RootCastData(Spell spell, List<RootWord> roots, int rootIndex)
    {
        Spell = spell;
        Roots = roots;
        RootIndex = rootIndex;
    }

    public Spell Spell { get; }
    public IReadOnlyList<RootWord> Roots { get; }
    public int RootIndex { get; }

    public bool IsLastRoot => RootIndex == Roots.Count - 1;
}
