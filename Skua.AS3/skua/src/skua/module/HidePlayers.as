package skua.module {
public class HidePlayers extends Module {
    public function HidePlayers() {
        super("HidePlayers");
    }

    override public function onToggle(game:*):void {
        if (!game || !game.world || !game.world.avatars) {
            return;
        }
        var avatars:* = game.world.avatars;
        for (var id:* in avatars) {
            var avatar:* = avatars[id];
            if (avatar && !avatar.isMyAvatar && avatar.pMC) {
                if (avatar.pMC.mcChar) avatar.pMC.mcChar.visible = !enabled;
                if (avatar.pMC.pname) avatar.pMC.pname.visible = !enabled;
                if (avatar.pMC.shadow) avatar.pMC.shadow.visible = !enabled;
                if (avatar.petMC) {
                    avatar.petMC.visible = !enabled;
                }
            }
        }
    }

    override public function onFrame(game:*):void {
        onToggle(game);
    }
}
}