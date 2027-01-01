package skua.api {

import skua.Main;

public class Combat {

    public function Combat() {
        super();
    }

    public static function magnetize():void {
        if (!Main.instance || !Main.instance.game || !Main.instance.game.world || !Main.instance.game.world.myAvatar) {
            return;
        }
        var myAvatar:* = Main.instance.game.world.myAvatar;
        var target:* = myAvatar.target;
        if (target && target.pMC && myAvatar.pMC) {
            target.pMC.x = myAvatar.pMC.x;
            target.pMC.y = myAvatar.pMC.y;
        }
    }

    public static function infiniteRange():void {
        if (!Main.instance || !Main.instance.game || !Main.instance.game.world || !Main.instance.game.world.actions) {
            return;
        }
        var active:Array = Main.instance.game.world.actions.active as Array;
        if (!active) {
            return;
        }
        var limit:int = Math.min(6, active.length);
        for (var i:int = 0; i < limit; i++) {
            if (active[i]) {
                active[i].range = 20000;
            }
        }
    }
}
}
