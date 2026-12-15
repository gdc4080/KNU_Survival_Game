using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace MainStage.Editor {
public static class MainStageReloadCheck {
 static bool ThumbFit(Transform pose, Transform[] parts, out float overlap, out float padClearance)
 {
  var guard=parts.First(t=>t.name=="Ventilated handguard");
  var local = guard.GetComponent<MeshFilter>().sharedMesh.bounds;
  var toPose = pose.worldToLocalMatrix * guard.localToWorldMatrix;
  var bounds = new Bounds(toPose.MultiplyPoint3x4(local.center), Vector3.zero);
  for (int i = 0; i < 8; i++)
  {
   var corner = new Vector3((i&1)==0 ? local.min.x : local.max.x,
       (i&2)==0 ? local.min.y : local.max.y, (i&4)==0 ? local.min.z : local.max.z);
   bounds.Encapsulate(toPose.MultiplyPoint3x4(corner));
  }
  var skin = parts.First(t=>t.name=="Glove surface Left support").GetComponent<SkinnedMeshRenderer>();
  padClearance = float.PositiveInfinity;
  float lowestContact = float.PositiveInfinity, highestContact = float.NegativeInfinity;
  // Above the lower bevel, only the thumb of the support glove rises on the left.
  const float bevel = .005f, contactLimit = .002f;
  foreach (var point in MainStageGloveCheck.BakePoints(pose, skin))
  {
   if (point.x >= bounds.center.x || point.y < bounds.min.y+bevel || point.y > bounds.max.y-bevel ||
       point.z < bounds.min.z+bevel || point.z > bounds.max.z-bevel) continue;
   float clearance = bounds.min.x-point.x;
   padClearance = Mathf.Min(padClearance, clearance);
   if (clearance <= contactLimit)
   {
    lowestContact = Mathf.Min(lowestContact, point.y);
    highestContact = Mathf.Max(highestContact, point.y);
   }
  }
  overlap = Mathf.Max(0f, -padClearance);
  return overlap < .0005f && padClearance < contactLimit && highestContact-lowestContact >= .004f;
 }
 public static IEnumerator Run(MainStagePlayer player, bool pistol = false) {
  var gun=player.GetComponentsInChildren<MainStageSidearm>(true).First(g=>g.automatic != pistol);
  var enemy=Object.FindAnyObjectByType<MainStageBoxEnemy>();if(enemy)enemy.gameObject.SetActive(false);
  Cursor.lockState=CursorLockMode.None; foreach(var weapon in player.GetComponentsInChildren<MainStageSidearm>(true))weapon.Equip(weapon==gun);
  var parts=gun.weaponPose.GetComponentsInChildren<Transform>(true);
  var mag=parts.First(t=>t.name==(pistol?"Pistol magazine body":"Magazine upper"));var palms=parts.Where(t=>t.name=="Left support palm"||t.name=="Right palm").OrderBy(t=>gun.weaponPose.InverseTransformPoint(t.position).x).ToArray();var hand=palms[0];var fixedHand=palms[1];var fixedRest=fixedHand.localPosition;
  var finger=pistol?null:parts.First(t=>t.name=="Left support fingertip");var fingerRest=finger?finger.localRotation:Quaternion.identity;
  float overlap=0,padClearance=0; bool thumbFit=pistol || ThumbFit(gun.weaponPose,parts,out overlap,out padClearance);
  bool skinFit=MainStageGloveCheck.Fits(gun.weaponPose);
  float restHeight=gun.weaponPose.localPosition.y;
  Vector3 rest=mag.localPosition, handRest=hand.localPosition;
  MainStagePistolUpgrade.Capture(player.viewCamera,pistol?"Artifacts/P9-grip-ready.png":"Artifacts/F30-grip-ready.png");
  gun.TickWeapon(Time.time,true,false);gun.TickWeapon(Time.time,false,true);
  Vector3 handStart=gun.weaponPose.InverseTransformPoint(hand.position);
  float handDescent=0; bool continuous=true;
  bool gravityDrop=true;
  float measuredDrop=0;
  if (pistol)
  {
   yield return new WaitUntil(()=>GameObject.Find("Discarded pistol magazine") || !gun.Reloading);
   var oldMag=GameObject.Find("Discarded pistol magazine");
   var body=oldMag ? oldMag.GetComponent<Rigidbody>() : null;
   gravityDrop=body && !oldMag.transform.parent && body.useGravity;
   if(body)
   {
    Vector3 release=body.position;
    Vector3 handAtRelease=gun.weaponPose.InverseTransformPoint(hand.position);
    continuous = handAtRelease.x < handStart.x-.025f && handAtRelease.y < handStart.y-.025f;
    Vector3 previous=handAtRelease;
    for(int sample=0; sample<3; sample++)
    {
     yield return new WaitForSeconds(.04f);
     Vector3 current=gun.weaponPose.InverseTransformPoint(hand.position);
     continuous &= current.y < previous.y-.002f;
     previous=current;
    }
    handDescent=handAtRelease.y-previous.y;
    measuredDrop=release.y-body.position.y;
    gravityDrop &= measuredDrop>.045f && body.linearVelocity.y < -.7f; // Independent world-space drop.

   }
   yield return new WaitUntil(()=>gun.ReloadProgress>=.5f || !gun.Reloading);
  }
  else yield return new WaitForSeconds(gun.reloadSeconds*.5f);
  skinFit &= MainStageGloveCheck.Fits(gun.weaponPose);
  float maxGap=0, dip=restHeight-gun.weaponPose.localPosition.y;
  if (!pistol)
  {
   var contactSurface=mag.GetComponent<Renderer>();
   foreach(var tip in parts.Where(t=>t.name.StartsWith("Left support finger end") || t.name=="Left support thumb end"))
   {
    var closest=contactSurface.transform.TransformPoint(contactSurface.localBounds.ClosestPoint(contactSurface.transform.InverseTransformPoint(tip.position)));
    maxGap=Mathf.Max(maxGap,Vector3.Distance(tip.position,closest));
   }
  }
  bool fingerGrasp=!finger || Quaternion.Angle(fingerRest,finger.localRotation)>12;
  if(!pistol)MainStagePistolUpgrade.Capture(player.viewCamera,"Artifacts/F30-mag-grip.png");
  bool extracted=Vector3.Distance(rest,mag.localPosition)>.15f;
  bool handMoved=Vector3.Distance(handRest,hand.localPosition)>.1f && Vector3.Distance(fixedRest,fixedHand.localPosition)<.001f;
  if(pistol)MainStagePistolUpgrade.Capture(player.viewCamera,"Artifacts/P9-reload-left.png");
  MainStageGloveCheck.CaptureWrist(player.viewCamera,gun.weaponPose,hand,pistol?"Artifacts/P9-reload-wrist.png":"Artifacts/F30-reload-wrist.png");
  gun.TickWeapon(Time.time,true,false);
  bool blocked=gun.Rounds==gun.magazineSize-1;
  yield return new WaitForSeconds(gun.reloadSeconds*.6f);
  gun.TickWeapon(Time.time,false,false);
  yield return null;
  bool restored=(!finger || Quaternion.Angle(fingerRest,finger.localRotation)<1) && Vector3.Distance(rest,mag.localPosition)<.001f && Vector3.Distance(handRest,hand.localPosition)<.001f && gun.Rounds==gun.magazineSize;
  gun.TickWeapon(Time.time,true,false);gun.TickWeapon(Time.time,false,true);
  yield return new WaitForSeconds(.55f);
  gun.Equip(false);gun.Equip(true);
  bool cancelled=Vector3.Distance(rest,mag.localPosition)<.001f && !gun.Reloading && gun.Rounds==gun.magazineSize-1;
  player.enabled=false;
  gun.TickWeapon(Time.time,false,true);
  yield return new WaitForSeconds(gun.reloadSeconds*.5f);
  bool removed=Vector3.Distance(rest,mag.localPosition)>.15f;
  gun.IsSprinting=true;gun.TickWeapon(Time.time,false,true);
  bool sprintCancelled=removed && !gun.Reloading && gun.Rounds==gun.magazineSize-1 && Vector3.Distance(rest,mag.localPosition)<.001f && Vector3.Distance(handRest,hand.localPosition)<.001f;
  gun.IsSprinting=false;gun.TickWeapon(Time.time+10,false,false);
  bool noRefill=gun.Rounds==gun.magazineSize-1 && !gun.Reloading;
  gun.TickWeapon(Time.time,false,true);gun.IsSprinting=true;gun.TickWeapon(Time.time+gun.reloadSeconds,false,false);
  bool finishRace=gun.Rounds==gun.magazineSize-1 && !gun.Reloading;
  File.WriteAllText(pistol?"Artifacts/Stage01-pistol-reload-check.txt":"Artifacts/Stage01-reload-check.txt",$"{(skinFit&&thumbFit&&(pistol || (maxGap<.012f && dip>.005f))&&fingerGrasp&&continuous&&gravityDrop&&extracted&&handMoved&&blocked&&restored&&cancelled&&sprintCancelled&&noRefill&&finishRace?"PASS":"FAIL")}: skinFit={skinFit}, thumbOverlap={overlap:F4}, thumbClearance={padClearance:F4}, dip={dip:F3}, tipCenterDistance={maxGap:F3}, fingerGrasp={fingerGrasp}, continuous={continuous}, handDescent={handDescent:F3}, gravityDrop={gravityDrop}, dropMetres={measuredDrop:F3}, extraction={extracted}, hand={handMoved}, firing blocked={blocked}, completion={restored}, switch cancel={cancelled}, sprint cancel/restoration={sprintCancelled}, no delayed refill={noRefill}, completion-frame cancel={finishRace}");
  EditorApplication.isPlaying=false;
 }
}}

