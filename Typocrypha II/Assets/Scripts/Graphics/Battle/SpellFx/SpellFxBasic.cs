using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SpellFxBasic", menuName = "SpellFx/Basic")]
public class SpellFxBasic : SpellFxDefinition
{
    [SerializeField] private FMODUnity.EventReference sfx;
    [SerializeField] private AnimationClip anim;
    public override Coroutine Play(MonoBehaviour parent, Caster target, Vector2 pos, bool isWorldSpace = false)
    {
        return parent.StartCoroutine(PlayCR(pos));
    }

    private IEnumerator PlayCR(Vector2 pos)
    {
        AudioManager.instance.PlaySFX(sfx);
        yield return new WaitUntil(AnimationPlayer.instance.Play(anim, pos));
    }
}
