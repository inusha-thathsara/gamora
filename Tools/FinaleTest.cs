using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using Gamora.Core;
using Gamora.Player;
using Gamora.Inventory;
using Gamora.Madusha;
using Gamora.World;
using Gamora.Cutscenes;
public class FinaleTest : MonoBehaviour {
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
public static void Boot(){var o=new GameObject("FinaleTest"); DontDestroyOnLoad(o);o.AddComponent<FinaleTest>();}
float end; GameObject p; Inventory inv;
void Update(){if(Time.realtimeSinceStartup>end && end>0){Debug.LogError("QA TIMEOUT "+SceneManager.GetActiveScene().name);Application.Quit(2);}}
void Check(bool ok,string msg){Debug.Log("QA "+msg+" "+ok);if(!ok)Application.Quit(3);if(!ok)throw new System.Exception(msg);}
IEnumerator Load(string s){
 if(inv)QuestState.SavePlayerState(inv,p.GetComponent<PlayerStats>());
 if(SceneManager.GetActiveScene().name!=s)SceneManager.LoadScene(s);
 yield return null;yield return null;Time.timeScale=2;
 yield return new WaitForSeconds(2);
 var f=FindAnyObjectByType<FirstPersonController>();
 while(!f.enabled)yield return null; Time.timeScale=2;
 p=f.gameObject;inv=p.GetComponent<Inventory>();Check(inv!=null,s+" player");
}
IEnumerator ResumeCamp(){
 SceneManager.LoadScene("MainMenu");
 yield return null;yield return null; yield return new WaitForSecondsRealtime(.5f);
 QuestState.ResetAll();
 GameSave.Continue(MadushaWorldFlow.RestoreVisited);
 yield return null;yield return null;
 while(ResumeState.Resuming)yield return null;
 Time.timeScale=2;
 var f=FindAnyObjectByType<FirstPersonController>();
 p=f.gameObject;inv=p.GetComponent<Inventory>();
 Check(QuestState.TowerActivated && RescueFlow.I!=null,"Continue night");
}
void Solve(LootContainer target, CrateLock pick)
{
// Sweep across the lock with the same motion and torque rules as the player.
pick.Step(-75,false,.05f);
for (int attempt=0; attempt<=30 && !target.IsOpened; attempt++)
{
    for(int i=0;i<30;i++) pick.Step(0,true,.05f);
    if(!target.IsOpened) pick.Step(5,false,.05f);
}
}
IEnumerator Start(){
end=Time.realtimeSinceStartup+520;Application.runInBackground=true;Application.targetFrameRate=60;GameSave.Clear();
yield return new WaitForSecondsRealtime(2);
Check(SceneManager.GetActiveScene().name=="MainMenu","menu");
QuestState.ResetAll();yield return Load("Beach");
Check(!Benchmark.Running,"benchmark blocked during play");
var crates = FindObjectsByType<LootContainer>();
var equipment = System.Array.Find(crates, c => c.IsEquipmentCrate);
var supplies = System.Array.FindAll(crates, c => c.IsLockedSupply);
Check(supplies.Length == 1 && supplies[0] != equipment && System.Array.FindAll(crates, c => c.RequiresPick).Length == 2,"only two Beach locks");
var supply = supplies[0];
string supplyName = supply.name;
var ordinary = System.Array.Find(crates, c => !c.RequiresPick);
ordinary.Interact(p);
Check(ordinary.IsOpened && !CrateLock.CapturesInput,"ordinary supply opens immediately");
supply.Interact(p);
Check(CrateLock.CapturesInput && !supply.IsOpened,"random supply locked");
var supplyPick = supply.GetComponent<CrateLock>();
Solve(supply,supplyPick);
yield return null;
Check(supply.IsOpened && !equipment.IsOpened,"supply opens independently");
Check(equipment && !equipment.IsOpened && !inv.Has("torch") && !inv.Has("military_radio"),"equipment starts locked");
equipment.Interact(p);
var pick = equipment.GetComponent<CrateLock>();
Check(pick && CrateLock.CapturesInput && Time.timeScale == 0,"pick mode");
yield return null;
for(int i=0;i<40;i++) pick.Step(0,true,.05f);
Check(!equipment.IsOpened && !inv.Has("torch") && !inv.Has("military_radio"),"failed turn gives no loot");
pick.Close();
yield return null;
Check(Time.timeScale > 0 && !CrateLock.CapturesInput,"cancel returns control");
equipment.Interact(p);
Solve(equipment,pick);
yield return null;
equipment.Interact(p);
Check(equipment.IsOpened && inv.GetCount("torch")==1 && inv.GetCount("military_radio")==1,"single equipment reward");
Check(ResumeState.Load()?.scene=="Beach","unlock checkpoint saved");
SceneManager.LoadScene("MainMenu");
yield return null; yield return null;
QuestState.ResetAll();
GameSave.Continue(MadushaWorldFlow.RestoreVisited);
yield return null; yield return null;
while(ResumeState.Resuming) yield return null;
p=FindAnyObjectByType<FirstPersonController>().gameObject;
inv=p.GetComponent<Inventory>();
equipment=System.Array.Find(FindObjectsByType<LootContainer>(), c => c.IsEquipmentCrate);
supplies = System.Array.FindAll(FindObjectsByType<LootContainer>(), c => c.IsLockedSupply);
Check(supplies.Length == 1 && supplies[0].name == supplyName && supplies[0].IsOpened,"Continue restores selected supply and lock state");
Check(equipment.IsOpened && inv.Has("torch") && inv.Has("military_radio"),"Continue keeps equipment crate open");
Time.timeScale=2;
var eq=p.GetComponent<PlayerEquipment>();eq.SetRadio(true);eq.SetTorch(true);yield return new WaitForSeconds(1);
Check(eq.RadioViewModel.GetComponentInChildren<Renderer>().bounds.size.magnitude>.2f && eq.TorchOn,"radio and torch");
yield return Load("Jungle");Check(inv.Has("military_radio"),"radio carried");
var l=FindAnyObjectByType<SymbolLock>();inv.Add("crystal_shard",3);l.TryInsertShards(p);
for(int i=0;i<l.dials.Length;i++)for(int k=0;k<10 && l.dials[i].Current!=l.code[i];k++){l.dials[i].Interact(p);yield return new WaitForSeconds(.65f);}
l.DialChanged();Check(l.Solved,"cave solved");inv.Add("fuse");
yield return Load("ArmyCamp");Check(!QuestState.TowerActivated&&!RescueFlow.Pending,"first camp");inv.Add("fuel");inv.Add("power_cable");
yield return Load("TowerSite");var initial=p.transform.position;
yield return new WaitForSecondsRealtime(15);
Check(p!=null && !p.GetComponent<PlayerStats>().IsDead && Vector3.Distance(p.transform.position,initial)<1,"tower idle stable");
var t=FindAnyObjectByType<TowerRepairController>();
t.InteractWithDevice(TowerDeviceType.Generator,p);Check(t.CurrentStep==TowerRepairStep.ConnectPowerCable,"refuel separate");
t.InteractWithDevice(TowerDeviceType.Generator,p);t.InteractWithDevice(TowerDeviceType.BreakerBox,p);t.InteractWithDevice(TowerDeviceType.RadioConsole,p);t.CompleteFrequencyTuning();t.InteractWithDevice(TowerDeviceType.RadioConsole,p);
Check(QuestState.TowerActivated,"transmission");yield return Load("ArmyCamp");yield return new WaitForSeconds(3);
Check(RescueFlow.Pending,"return");Check(CampNight.Batteries.Count==2,"two batteries");
CampNight.Batteries[0].Interact(p);
int count=inv.GetCount("battery");
Check(FindObjectsByType<TorchBattery>().Length==1 && TorchBattery.I!=null,"one night battery");
Check(TorchBattery.I.charge<=.071f,"low on arrival");
var torch=p.GetComponent<PlayerEquipment>();
TorchBattery.I.charge=0;torch.SetTorch(true);yield return null;yield return null;
Check(!torch.TorchOn,"empty battery disables torch");
TorchBattery.I.Recharge();Check(TorchBattery.I.charge==1,"recharge");
torch.SetTorch(true);yield return new WaitForSeconds(.3f);
Check(TorchBattery.I.charge<1,"torch drains");torch.SetTorch(false);
TorchBattery.I.charge=.62f;
RescueFlow.Flares[2].GetComponent<RescueFlare>().Interact(p);
FindAnyObjectByType<ResumeState>().Save();
Check(ResumeState.Load().flareMask==4,"third flare only saved");
yield return ResumeCamp();
yield return new WaitForSeconds(2.2f);
Check(RescueFlow.LitMask()==4 && RescueFlow.FlaresLit==1,"flare identity restored");
Check(TorchBattery.I!=null && Mathf.Abs(TorchBattery.I.charge-.62f)<.01f,"torch charge restored");
Check(CampNight.Batteries.Count==2 && CampNight.Batteries[0]==null && CampNight.Batteries[1]!=null && inv.GetCount("battery")==count,"battery not duplicated");
foreach(var r in FindObjectsByType<RescueFlare>())r.Interact(p);
Check(RescueFlow.FlaresLit==3,"flares");
FindAnyObjectByType<ResumeState>().Save();
Check(ResumeState.Load().holdLeft==60f,"immediate save has 60 seconds");
yield return ResumeCamp();
while(!CampNight.HoldOut)yield return null;
typeof(CampNight).GetField("_nextHunt",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(CampNight.I,float.MaxValue);
Check(CampNight.HoldLeft>58f,"rescue countdown fully restored");
while(CampNight.HoldLeft>4.5f){p.GetComponent<PlayerStats>().Heal(100);yield return null;}
FindAnyObjectByType<ResumeState>().Save();
float left=ResumeState.Load().holdLeft;
Debug.Log("QA seconds left "+left);Check(left>0 && left<5,"save in final seconds");
yield return ResumeCamp();
while(!CampNight.HoldOut)yield return null;
typeof(CampNight).GetField("_nextHunt",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(CampNight.I,float.MaxValue);
Check(Mathf.Abs(CampNight.HoldLeft-left)<.5f,"exact remaining time restored");
var heli=FindAnyObjectByType<HelicopterFinaleController>();while(!heli.HelicopterLanded){p.GetComponent<PlayerStats>().Heal(100);yield return null;}
Debug.Log("QA landed");var b=FindAnyObjectByType<HelicopterBoardTrigger>();p.GetComponent<CharacterController>().enabled=false;p.transform.position=b.transform.position+Vector3.right*2;b.Interact(p);
while(!QuestState.Escaped)yield return null;Debug.Log("QA ESCAPED");
while(SceneManager.GetActiveScene().name!="MainMenu"){Time.timeScale=3;yield return null;}
yield return null;
Check(!GameSave.HasSave && ResumeState.Load()==null,"credits to menu and save cleared");
Debug.Log("QA STORY COMPLETE");Application.Quit(0);
}
}
