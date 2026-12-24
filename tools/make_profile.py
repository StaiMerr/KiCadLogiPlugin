"""Builds the default Actions Ring profile: python tools/make_profile.py

Edit RING / FOLDERS, run it, rebuild the plugin. Fails when an action is missing in Bindings.cs.
Options+ applies a default profile only when the user has none for KiCad yet.
"""
import base64, json, re, uuid, zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "src"

# Clockwise from the top. "~" marks a scroll action, "/" a folder.
RING = ["route", "via", "~rotate", "~layer", "check", "/Fabrication", "/Tools", "switch"]
FOLDERS = {
    "Tools": ["3d", "fill", "update", "~grid", "~width", "measure", "properties", "fit"],
    "Fabrication": ["jlc", "ibom", "gerber", "drill", "pos", "bom", "step", "stats"],
}
FOLDER_ICONS = {"Tools": "properties", "Fabrication": "fab"}

COMMAND = "$KiCad___Loupedeck.KiCadPlugin.KiCadCommand___"
SCROLL = "$KiCad___Loupedeck.KiCadPlugin.KiCadScroll___"
GENERIC = "$@Generic___"
SEPARATOR = "#\u00a4%&+?"  # how the service escapes "___" inside a nested action name
DEVICES = "Loupedeck.Service.Devices.Loupedeck7Devices."


def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, "kicad-logi-plugin/" + name).hex.upper()


def typed(name, /, **values):
    return {"$type": f"{name}, LoupedeckService", **values}


def control(index, slot=None):
    press = rotate = None
    if slot and slot[0] == "~":
        rotate = SCROLL + slot[1:]
        press = GENERIC + "@AdjustmentAsCommand___" + rotate.replace("___", SEPARATOR)
    elif slot and slot[0] == "/":
        press = GENERIC + "@ProfileAction___" + guid(slot[1:])
    elif slot:
        press = COMMAND + slot
    return typed(DEVICES + "ProfileLayoutControl7", controlId=index, pressAction=press, rotateAction=rotate)


def page(name, title, slots):
    controls = [control(i, s) for i, s in enumerate(slots)]
    return typed(DEVICES + "ProfileLayoutPage7", name=guid(name), displayName=title, description=None, controls=controls)


def folder_action(name):
    parameters = {"$type": "Loupedeck.ActionEditorActionParameters, PluginApi",
                  "parameters": {"$type": "Loupedeck.StringDictionaryNoCase, PluginApi", "folderName": name}, "count": 1}
    return typed("Loupedeck.Service.ApplicationProfileCommand", isCommand=True,
                 name=GENERIC + "@ProfileAction___" + guid(name), templateActionName=GENERIC + "@OpenFolder",
                 actionParameters=parameters, displayName=name, description="Group and nest multiple actions",
                 groupName="Folders", superGroupName="@navigation", isProfileAction=True, isMultiState=False,
                 isResetCommand=False, adjustmentName=None, states=None)


def folder_icon(name):
    svg = (SRC / "icons" / (FOLDER_ICONS[name] + ".svg")).read_bytes()
    area = {"x": 0, "y": 0, "width": 100, "height": 100, "isFullScreen": True}
    return {"backgroundColor": 0xFF000000, "items": [{
        "$type": "Loupedeck.Service.ActionIconImageItem, LoupedeckShared", "image": base64.b64encode(svg).decode(),
        "imageFileName": FOLDER_ICONS[name] + ".svg", "imageColor": 0xFFFFFFFF, "imageRotation": "None",
        "isVisible": True, "itemType": "Image", "area": area}]}


def check():
    known = set(re.findall(r'\["([a-z0-9]+)"\]', (SRC / "Bindings.cs").read_text(encoding="utf-8")))
    for title, slots in {"RING": RING, **FOLDERS}.items():
        assert len(slots) == 8, f"{title}: the ring has 8 slots"
        for slot in slots:
            assert slot[1:] in FOLDERS if slot[0] == "/" else slot.lstrip("~") in known, f"{title}: unknown {slot}"


def main():
    check()
    profile = guid("profile")
    workspace = typed(DEVICES + "ProfileLayoutWorkspace7", name=guid("workspace"), displayName="Workspace 1",
                      description=None, pressPages=[page("ring", "Page (1)", RING)],
                      rotatePages=[page("dial", "Dial Page", [None] * 8)])
    mode = typed(DEVICES + "ProfileLayoutMode7", deviceType="Loupedeck72", modeName="main", parentModeName=None,
                 actions=None, dynamicButtonPages=None, dynamicEncoderPages=None, workspaces=[workspace],
                 homeWorkspaceName=guid("workspace"))
    layout = typed(DEVICES + "ProfileLayout7", deviceType="Loupedeck72", profileFlags="None", layoutModes=[mode],
                   folderPages=[page(name, name, slots) for name, slots in FOLDERS.items()])
    info = typed("Loupedeck.Service.ApplicationProfile", name=profile, profileFlags="None",
                 displayName="KiCad", description="", deviceType="Loupedeck72", applicationName="@_kicad",
                 nativePluginName="KiCad", hasNativePlugin=True, additionalNativePluginNames=[],
                 lastModifiedTimeUtc="2026-12-24T00:00:00Z",
                 profileSettings={"$type": "Loupedeck.DictionaryNoCase`1[[System.String, System.Private.CoreLib]], PluginApi"},
                 actionImages90=None, actionImages60=None, wheelImages=None, actionColors=None, layout=layout,
                 macroCommands=[], macroAdjustments=[], profileCommands=[], profileAdjustments=[],
                 profileActions=[folder_action(name) for name in FOLDERS])
    application = typed("Loupedeck.Service.SupportedApplicationInfo", name="@_kicad", displayName="KiCad",
                        description=None, deviceType="Loupedeck72", nativePluginName="KiCad", hasNativePlugin=True,
                        processOrBundleName=None, modes=[typed("Loupedeck.Service.ApplicationMode", name="main",
                                                               parentModeName=None, displayName="Main")],
                        defaultProfileName=profile, isEnabled=True)

    target = SRC / "package" / "profiles" / "DefaultProfile72.lp5"
    target.parent.mkdir(exist_ok=True)
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as lp5:
        def add(name, content):
            lp5.writestr(zipfile.ZipInfo(name), content if isinstance(content, (str, bytes)) else json.dumps(content, indent=1))
        add("ProfileInfo.json", info)
        add("ApplicationInfo.json", application)
        add("ApplicationIcon.png", (SRC / "package/metadata/Icon256x256.png").read_bytes())
        add("metadata/LoupedeckPackage.yaml", f"type: Profile5\nname: {profile}\ndisplayName: KiCad\nversion: 1.0\n")
        add("metadata/AdvancedInfo.json", {"additionalPluginNames": ["KiCad"]})
        for name in FOLDERS:
            add(f"ActionIcons/{GENERIC}@ProfileAction___{guid(name)}.ict", folder_icon(name))
    print("written", target)


main()
