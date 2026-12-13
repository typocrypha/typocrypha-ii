using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BEFunctionSetBgm : BattleEventFunction
{
    public string bgm;
    public override void Run()
    {
        AudioManager.instance.PlayBGM(bgm);
    }
}
