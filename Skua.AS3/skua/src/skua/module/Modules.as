package skua.module {
import flash.events.Event;

import skua.Main;

public class Modules {
    private static var _modules:* = {};

    public static function getModule(name:String):Module {
        return _modules[name];
    }

    public static function registerModule(m:Module):void {
        _modules[m.name] = m;
    }

    public static function enable(name:String):void {
        var module:Module = getModule(name);
        if (module != null) {
            var toggle:Boolean = !module.enabled;
            module.enabled = true;
            if (toggle && Main.instance && Main.instance.getGame()) {
                try {
                    module.onToggle(Main.instance.getGame());
                } catch (ex:Error) {}
            }
        }
    }

    public static function disable(name:String):void {
        var module:Module = getModule(name);
        if (module != null) {
            var toggle:Boolean = module.enabled;
            module.enabled = false;
            if (toggle && Main.instance && Main.instance.getGame()) {
                try {
                    module.onToggle(Main.instance.getGame());
                } catch (ex:Error) {}
            }
        }
    }

    public static function handleFrame(e:Event):void {
        var game:* = Main.instance ? Main.instance.getGame() : null;
        if (!game) return;
        for (var name:String in _modules) {
            var module:Module = _modules[name];
            if (module.enabled) {
                try {
                    module.onFrame(game);
                } catch (ex:Error) {}
            }
        }
    }

    public static function init():void {
        registerModule(new QuestRequirementWiki());
        registerModule(new QuestItemRates());
        registerModule(new HidePlayers());
        registerModule(new DisableCollisions());
        registerModule(new DisableFX());
    }
}
}