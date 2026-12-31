package skua {
import flash.events.Event;
import flash.events.IOErrorEvent;
import flash.events.ProgressEvent;
import flash.events.SecurityErrorEvent;
import flash.external.ExternalInterface;
import flash.net.Socket;
import flash.utils.ByteArray;

import skua.api.Auras;
import skua.api.Combat;
import skua.api.Inventory;
import skua.api.Monster;
import skua.api.Player;
import skua.api.Server;
import skua.api.Shop;
import skua.api.Skills;
import skua.api.World;
import skua.module.Modules;
import skua.remote.RemoteRegistry;
import skua.util.SafeJson;

public class Externalizer {
    private var _useSocket:Boolean = false;
    private var _socket:Socket = null;
    private var _connected:Boolean = false;
    private var _token:String = "";
    private var _callbacks:Object = {};
    private var _pendingOut:Array = [];
    private var _rxBuf:ByteArray = new ByteArray();

    public function Externalizer() {
        super();
    }

    public function init(root:Main):void {
        var params:Object = (root && root.loaderInfo) ? root.loaderInfo.parameters : null;
        var portStr:String = (params && params.skuaPort) ? String(params.skuaPort) : "";
        var port:int = parseInt(portStr, 10);
        if (port > 0 && port <= 65535) {
            _useSocket = true;
            _token = (params && params.skuaToken) ? String(params.skuaToken) : "";
            trace("[SkuaBridge] Using loopback TCP bridge on 127.0.0.1:" + port);
        }

        // Core initialization
        this.addCallback("loadClient", Main.loadGame);
        this.addCallback("setBackgroundValues", Main.setBackgroundValues);
        this.addCallback("isTrue", Main.isTrue);
        this.addCallback("isNull", Main.isNull);

        // Game object access
        this.addCallback("getGameObject", Main.getGameObject);
        this.addCallback("getGameObjectS", Main.getGameObjectS);
        this.addCallback("getGameObjectKey", Main.getGameObjectKey);
        this.addCallback("setGameObject", Main.setGameObject);
        this.addCallback("setGameObjectKey", Main.setGameObjectKey);
        this.addCallback("getArrayObject", Main.getArrayObject);
        this.addCallback("setArrayObject", Main.setArrayObject);
        this.addCallback("callGameFunction", Main.callGameFunction);
        this.addCallback("callGameFunction0", Main.callGameFunction0);
        this.addCallback("selectArrayObjects", Main.selectArrayObjects);

        // Server
        this.addCallback("connectToServer", Server.connectToServer);
        this.addCallback("clickServer", Server.clickServer);

        // Player
        this.addCallback("isLoggedIn", Player.isLoggedIn);
        this.addCallback("isKicked", Player.isKicked);
        this.addCallback("walkTo", Player.walkTo);
        this.addCallback("untargetSelf", Player.untargetSelf);
        this.addCallback("attackPlayer", Player.attackPlayer);
        this.addCallback("getAvatar", Player.getAvatar);
        this.addCallback("getLoadouts", Player.getLoadouts);
        this.addCallback("gender", Player.Gender);
        this.addCallback("rejectExcept", Player.rejectExcept);

        // World
        this.addCallback("jumpCorrectRoom", World.jumpCorrectRoom);
        this.addCallback("disableDeathAd", World.disableDeathAd);
        this.addCallback("skipCutscenes", World.skipCutscenes);
        this.addCallback("hidePlayers", World.hidePlayers);
        this.addCallback("disableFX", World.disableFX);
        this.addCallback("killLag", World.killLag);

        // Monster
        this.addCallback("availableMonsters", Monster.availableMonstersInCell);
        this.addCallback("getMonsters", Monster.getMonsters);
        this.addCallback("getTargetMonster", Monster.getTargetMonster);
        this.addCallback("attackMonsterName", Monster.attackMonsterByName);
        this.addCallback("attackMonsterID", Monster.attackMonsterByID);
        this.addCallback("selectMonsterName", Monster.selectMonsterByName);
        this.addCallback("selectMonsterID", Monster.selectMonsterByID);

        // Skills
        this.addCallback("canUseSkill", Skills.canUseSkill);
        this.addCallback("skillCooldownRemaining", Skills.skillCooldownRemaining);
        this.addCallback("globalCooldownRemaining", Skills.globalCooldownRemaining);
        this.addCallback("useSkill", Skills.useSkill);

        // Combat
        this.addCallback("infiniteRange", Combat.infiniteRange);
        this.addCallback("magnetize", Combat.magnetize);

        // Inventory
        this.addCallback("hasInventoryCategories", Inventory.hasInventoryCategories);
        this.addCallback("inventoryBagUsedSlots", Inventory.inventoryBagUsedSlots);
        this.addCallback("inventoryMiscSlots", Inventory.inventoryMiscSlots);
        this.addCallback("inventoryMiscUsedSlots", Inventory.inventoryMiscUsedSlots);
        this.addCallback("isFavoriteItem", Inventory.isFavoriteItem);
        this.addCallback("inventoryPool", Inventory.inventoryPool);
        this.addCallback("inventoryHasSpaceFor", Inventory.inventoryHasSpaceFor);

        // Shop
        this.addCallback("buyItemByName", Shop.buyItemByName);
        this.addCallback("buyItemByID", Shop.buyItemByID);
        this.addCallback("getShopItem", Shop.getShopItem);
        this.addCallback("getShopItemByID", Shop.getShopItemByID);
        this.addCallback("getUnmetPurchaseRequirements", Shop.getUnmetPurchaseRequirements);

        // Auras
        this.addCallback("getSubjectAuras", Auras.getSubjectAuras);
        this.addCallback("GetAuraSnapshots", Auras.GetAuraSnapshots);
        this.addCallback("GetAuraRuleStacks", Auras.GetAuraRuleStacks);
        this.addCallback("HasAnyActiveAura", Auras.HasAnyActiveAura);
        this.addCallback("GetPlayerAura", Auras.GetPlayerAura);
        this.addCallback("GetMonsterAuraByName", Auras.GetMonsterAuraByName);
        this.addCallback("GetMonsterAuraByID", Auras.GetMonsterAuraByID);
        this.addCallback("rebuildAuraArray", Auras.rebuildAuraArray);
        this.addCallback("GetAurasValue", Auras.GetAurasValue);
        this.addCallback("rebuilduoTree", Auras.rebuilduoTree);
        this.addCallback("rebuildmonTree", Auras.rebuildmonTree);

        // Packets
        this.addCallback("sendClientPacket", Main.sendClientPacket);
        this.addCallback("catchPackets", Main.catchPackets);

        // Utilities
        this.addCallback("injectScript", Main.injectScript);

        // Remote Registry
        this.addCallback("lnkCreate", RemoteRegistry.ext_create);
        this.addCallback("lnkDestroy", RemoteRegistry.ext_destroy);
        this.addCallback("lnkGetChild", RemoteRegistry.ext_getChild);
        this.addCallback("lnkDeleteChild", RemoteRegistry.ext_deleteChild);
        this.addCallback("lnkGetValue", RemoteRegistry.ext_getValue);
        this.addCallback("lnkSetValue", RemoteRegistry.ext_setValue);
        this.addCallback("lnkCall", RemoteRegistry.ext_call);
        this.addCallback("lnkGetArray", RemoteRegistry.ext_getArray);
        this.addCallback("lnkSetArray", RemoteRegistry.ext_setArray);

        // Function Call Registry
        this.addCallback("fcCreate", RemoteRegistry.ext_fcCreate);
        this.addCallback("fcPush", RemoteRegistry.ext_fcPushArgs);
        this.addCallback("fcPushDirect", RemoteRegistry.ext_fcPushArgsDirect);
        this.addCallback("fcClear", RemoteRegistry.ext_fcClearArgs);
        this.addCallback("fcCallFlash", RemoteRegistry.ext_fcCallFlash);
        this.addCallback("fcCall", RemoteRegistry.ext_fcCall);

        // Modules
        this.addCallback("modEnable", Modules.enable);
        this.addCallback("modDisable", Modules.disable);

        if (_useSocket) {
            this.debug("Externalizer::init done (Artix Ruffle TCP bridge).");
            this.call("requestLoadGame");
            this.connectSocket(port);
        } else {
            this.debug("Externalizer::init done.");
            this.call("requestLoadGame");
        }
    }

    private function connectSocket(port:int):void {
        _socket = new Socket();
        _socket.addEventListener(Event.CONNECT, onSocketConnect);
        _socket.addEventListener(ProgressEvent.SOCKET_DATA, onSocketData);
        _socket.addEventListener(Event.CLOSE, onSocketClose);
        _socket.addEventListener(IOErrorEvent.IO_ERROR, onSocketError);
        _socket.addEventListener(SecurityErrorEvent.SECURITY_ERROR, onSocketSecurityError);
        _socket.connect("127.0.0.1", port);
    }

    private function onSocketConnect(e:Event):void {
        _connected = true;
        trace("[SkuaBridge] Connected to Skua host.");
        sendRawLine(SafeJson.stringify({ t: "hello", token: _token }));
        while (_pendingOut.length > 0) {
            var line:String = String(_pendingOut.shift());
            sendRawLine(line);
        }
        try {
            _socket.flush();
        } catch (ex:Error) {
            trace("[SkuaBridge] Flush error: " + ex);
        }
    }

    private function onSocketClose(e:Event):void {
        _connected = false;
        trace("[SkuaBridge] Socket closed.");
    }

    private function onSocketError(e:IOErrorEvent):void {
        _connected = false;
        trace("[SkuaBridge] Socket IOError: " + e.text);
    }

    private function onSocketSecurityError(e:SecurityErrorEvent):void {
        _connected = false;
        trace("[SkuaBridge] Socket SecurityError: " + e.text);
    }

    private function onSocketData(e:ProgressEvent):void {
        if (!_socket || !_socket.connected) {
            return;
        }
        var avail:uint = _socket.bytesAvailable;
        if (avail == 0) {
            return;
        }
        _rxBuf.position = _rxBuf.length;
        _socket.readBytes(_rxBuf, _rxBuf.length, avail);

        var start:uint = 0;
        var len:uint = _rxBuf.length;
        for (var i:uint = 0; i < len; i++) {
            if (_rxBuf[i] == 10) { // '\n'
                var lineLen:uint = i - start;
                if (lineLen > 0) {
                    _rxBuf.position = start;
                    var line:String = _rxBuf.readUTFBytes(lineLen);
                    if (line.length > 0 && line.charCodeAt(line.length - 1) == 13) {
                        line = line.substr(0, line.length - 1);
                    }
                    if (line.length > 0) {
                        handleIncomingLine(line);
                    }
                }
                start = i + 1;
            }
        }

        if (start > 0) {
            var remaining:uint = len - start;
            var nextBuf:ByteArray = new ByteArray();
            if (remaining > 0) {
                nextBuf.writeBytes(_rxBuf, start, remaining);
            }
            _rxBuf = nextBuf;
        }
    }

    private function handleIncomingLine(line:String):void {
        var msg:Object = null;
        try {
            msg = JSON.parse(line);
        } catch (parseErr:Error) {
            trace("[SkuaBridge] Bad JSON from host: " + parseErr);
            return;
        }

        if (msg == null || msg.id === undefined) {
            return;
        }

        var id:int = int(msg.id);
        var fnName:String = String(msg.name);
        var args:Array = (msg.args is Array) ? (msg.args as Array) : [];
        var fn:Function = _callbacks[fnName] as Function;

        if (fn == null) {
            sendRawLine(SafeJson.stringify({ id: id, ok: false, err: "Unknown callback: " + fnName }));
            flushSafe();
            return;
        }

        try {
            var res:* = fn.apply(null, args);
            sendRawLine(SafeJson.stringify({ id: id, ok: true, r: (res === undefined ? null : res) }));
        } catch (ex:Error) {
            var errMsg:String = ex ? (ex.name + ": " + ex.message) : "Unknown AS3 error";
            sendRawLine(SafeJson.stringify({ id: id, ok: false, err: errMsg }));
        }
        flushSafe();
    }

    private function sendRawLine(line:String):void {
        if (!_connected || !_socket || !_socket.connected) {
            _pendingOut.push(line);
            return;
        }
        try {
            _socket.writeUTFBytes(line + "\n");
        } catch (ex:Error) {
            trace("[SkuaBridge] Write error: " + ex);
        }
    }

    private function flushSafe():void {
        if (_connected && _socket && _socket.connected) {
            try {
                _socket.flush();
            } catch (ex:Error) {
                trace("[SkuaBridge] Flush error: " + ex);
            }
        }
    }

    public function addCallback(name:String, func:Function):void {
        if (_useSocket) {
            _callbacks[name] = func;
        } else {
            ExternalInterface.addCallback(name, func);
        }
    }

    public function call(name:String, ...rest):* {
        if (_useSocket) {
            sendRawLine(SafeJson.stringify({ t: "call", name: name, args: rest }));
            flushSafe();
            return null;
        }
        return ExternalInterface.call(name, rest);
    }

    public function debug(message:String):void {
        trace("[Skua] " + message);
        this.call("debug", message);
    }
}
}
