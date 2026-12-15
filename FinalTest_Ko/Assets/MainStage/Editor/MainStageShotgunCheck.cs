using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace MainStage.Editor {
 public static class MainStageShotgunCheck {
 public static IEnumerator Run(MainStagePlayer player){
  player.enabled=false;Cursor.lockState=CursorLockMode.None;
  var enemy=UnityEngine.Object.FindAnyObjectByType<MainStageBoxEnemy>();if(enemy)enemy.gameObject.SetActive(false);
  var guns=player.GetComponentsInChildren<MainStageSidearm>(true);var gun=guns.First(g=>g.shotgun);
  foreach(var g in guns)g.Equip(g==gun);
  var parts=gun.weaponPose.GetComponentsInChildren<Transform>(true);var pump=parts.First(t=>t.name=="Pump");
  var palms=parts.Where(t=>t.name=="Right palm"||t.name=="Left support palm").OrderBy(t=>gun.weaponPose.InverseTransformPoint(t.position).x).ToArray();
  var finger=parts.First(t=>t.name=="Left support fingertip");var fingerRest=finger.localRotation;
  float readyHeight=gun.weaponPose.localPosition.y;
  var hand=palms[0];Vector3 pumpRest=pump.localPosition, handRest=hand.localPosition;
  void Require(bool ok,string message){if(ok)return;File.WriteAllText("Artifacts/Stage01-shotgun-check.txt","FAIL: "+message);EditorApplication.isPlaying=false;throw new Exception(message);}
  yield return new WaitForSeconds(.3f);
  Require(MainStageGloveCheck.Fits(gun.weaponPose),"Ready glove surface");Require(gun.Rounds==8,"Initial ammo");gun.TickWeapon(Time.time,true,false);
  yield return new WaitForSeconds(.3f);
  MainStagePistolUpgrade.Capture(player.viewCamera,"Artifacts/S8-pump-grip.png");
  Require(MainStageGloveCheck.Fits(gun.weaponPose),"Pump glove surface");Require(gun.Rounds==7,"One shell per shot");
  Require(Vector3.Distance(pump.localPosition,pumpRest)>.07f,"Pump did not retract");
  Require(Vector3.Distance(hand.localPosition,handRest)>.07f,"Left hand did not follow");
  Require(gun.weaponPose.GetComponentsInChildren<LineRenderer>().Length==10,"Ten pellet traces");
  yield return new WaitForSeconds(.55f);
  Require(Vector3.Distance(pump.localPosition,pumpRest)<.001f,"Pump did not return");
  gun.TickWeapon(Time.time,true,false);yield return new WaitForSeconds(.1f);gun.TickWeapon(Time.time,false,true);
  yield return new WaitForSeconds(.35f);
  Require(MainStageGloveCheck.Fits(gun.weaponPose),"Reload glove surface");Require(Quaternion.Angle(finger.localRotation,fingerRest)>12,"Shell grasp missing");
  MainStagePistolUpgrade.Capture(player.viewCamera,"Artifacts/S8-shell-grip.png");
  MainStageGloveCheck.CaptureWrist(player.viewCamera,gun.weaponPose,hand,"Artifacts/S8-reload-wrist.png");
  Require(gun.weaponPose.localPosition.y < readyHeight-.005f,"Reload should lower the shotgun");
  Require(gun.Rounds==6,"Reload refilled early");
  Require(Vector3.Distance(pump.localPosition,pumpRest)<.001f,"Reload pump reset");
  Require(gun.weaponPose.Find("Reload shell").gameObject.activeSelf,"Visible shell missing");
  yield return new WaitForSeconds(.36f);gun.TickWeapon(Time.time,false,false);
  Require(gun.Rounds==7 && gun.Reloading,"Single shell insertion");
  gun.IsSprinting=true;gun.TickWeapon(Time.time,false,false);gun.IsSprinting=false;
  Require(Quaternion.Angle(finger.localRotation,fingerRest)<1,"Finger reset missing");
  Require(!gun.Reloading && gun.Rounds==7,"Sprint cancelled inserted shell");
  Require(!gun.weaponPose.Find("Reload shell").gameObject.activeSelf,"Shell not hidden on cancel");
  gun.TickWeapon(Time.time,false,true);yield return new WaitForSeconds(.9f);gun.TickWeapon(Time.time,false,false);yield return null;
  Require(gun.Rounds==8&&!gun.Reloading,"Full reload completion");
  gun.TickWeapon(Time.time,true,false);yield return new WaitForSeconds(.3f);gun.Equip(false);
  Require(Vector3.Distance(pump.localPosition,pumpRest)<.001f && Vector3.Distance(hand.localPosition,handRest)<.001f,"Switch reset");
  File.WriteAllText("Artifacts/Stage01-shotgun-check.txt","PASS: 8 shells, one shell consumed, 10 pellet traces, pump and left-hand retract/return, reload resets pump, visible shell, one-at-a-time ammo, sprint cancellation retains inserted shell, full reload, weapon-switch reset.");
  EditorApplication.isPlaying=false;
 }
 }
}
