using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SpellFxSequence", menuName = "SpellFx/Sequence")]
public class SpellFxSequence : SpellFxDefinition
{
    [SerializeField] private List<SpellFxDefinition> sequence;

    public override Coroutine Play(MonoBehaviour parent, Caster target, Vector2 pos, bool isWorldSpace = false)
    {
        return parent.StartCoroutine(PlayCR(parent, target, pos, isWorldSpace));
    }

    private IEnumerator PlayCR(MonoBehaviour parent, Caster target, Vector2 pos, bool isWorldSpace)
    {
        foreach(var fx in sequence)
        {
            yield return fx.Play(parent, target, pos, isWorldSpace);
        }
    }
}
