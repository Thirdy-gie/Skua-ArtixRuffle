package skua.util {
import flash.events.Event;
import flash.utils.describeType;

public class SafeJson {
    private static const MAX_DEPTH:int = 12;

    public static function stringify(val:*):String {
        if (val === null || val === undefined) {
            return "null";
        }
        if (val is Event) {
            return stringifyEvent(val);
        }
        if (val is Class) {
            return stringifyClass(val as Class);
        }
        try {
            return JSON.stringify(val);
        } catch (ex:Error) {
            return fallbackStringify(val, 0);
        }
        return "null";
    }

    private static function stringifyClass(cls:Class):String {
        var out:Object = {};
        try {
            var desc:XML = describeType(cls);
            var c:XML;
            var name:String;
            for each (c in desc.constant) {
                name = String(c.@name);
                if (name && name != "prototype") {
                    try { out[name] = cls[name]; } catch (ce:Error) {}
                }
            }
            for each (c in desc.variable) {
                name = String(c.@name);
                if (name && name != "prototype") {
                    try { out[name] = cls[name]; } catch (ve:Error) {}
                }
            }
            for each (c in desc.accessor) {
                var access:String = String(c.@access);
                name = String(c.@name);
                if (name && name != "prototype" && (access == "readonly" || access == "readwrite")) {
                    try { out[name] = cls[name]; } catch (ae:Error) {}
                }
            }
        } catch (ex:Error) {
        }
        return stringify(out);
    }

    public static function stringifyEvent(evt:*):String {
        if (evt === null || evt === undefined) {
            return "null";
        }
        var plain:Object = {};
        if ("params" in evt) {
            plain.params = evt.params;
        }
        for (var k:String in evt) {
            if (k == "type" || k == "bubbles" || k == "cancelable" || k == "eventPhase" || k == "target" || k == "currentTarget") {
                continue;
            }
            plain[k] = evt[k];
        }
        try {
            return JSON.stringify(plain);
        } catch (ex:Error) {
            return fallbackStringify(plain, 0);
        }
        return "{}";
    }

    private static function fallbackStringify(val:*, depth:int):String {
        if (val === null || val === undefined) {
            return "null";
        }
        if (val is Boolean) {
            return val ? "true" : "false";
        }
        if (val is Number) {
            var n:Number = Number(val);
            if (!isFinite(n)) {
                return "null";
            }
            if (Math.floor(n) === n && Math.abs(n) < 9007199254740992) {
                return n.toFixed(0);
            }
            return String(n);
        }
        if (val is String) {
            return JSON.stringify(String(val));
        }
        if (depth >= MAX_DEPTH) {
            return "null";
        }
        if (val is Array) {
            var arr:Array = val as Array;
            var aParts:Array = [];
            for (var i:int = 0; i < arr.length; i++) {
                aParts.push(fallbackStringify(arr[i], depth + 1));
            }
            return "[" + aParts.join(",") + "]";
        }
        if (val is Event) {
            var evPlain:Object = {};
            if ("params" in val) {
                evPlain.params = val.params;
            }
            return fallbackStringify(evPlain, depth + 1);
        }
        if (val is Class) {
            return stringifyClass(val as Class);
        }
        var oParts:Array = [];
        for (var key:String in val) {
            var v:* = val[key];
            if (v is Function) {
                continue;
            }
            oParts.push(JSON.stringify(key) + ":" + fallbackStringify(v, depth + 1));
        }
        return "{" + oParts.join(",") + "}";
    }
}
}
