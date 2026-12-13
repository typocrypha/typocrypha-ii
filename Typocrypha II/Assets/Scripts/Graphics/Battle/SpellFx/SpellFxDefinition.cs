using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class SpellFxDefinition : ScriptableObject
{
    public abstract Coroutine Play(MonoBehaviour parent, Caster target, Vector2 pos, bool isWorldSpace = false);
}
