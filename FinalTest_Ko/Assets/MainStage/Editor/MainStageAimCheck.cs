using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace MainStage.Editor {
public static class MainStageAimCheck {
 public static IEnumerator Run(MainStagePlayer player) {
  var gun=player.GetComponentsInChildren<MainStageSidearm>(true).First(g=>g.automatic);
  var enemy=UnityEngine.Object.FindAnyObjectByType<MainStageBoxEnemy>();if(enemy)enemy.gameObject.SetActive(false);
  Cursor.lockState=CursorLockMode.None;
  var parts=gun.weaponPose.GetComponentsInChildren<Transform>(true);
  var front=parts.First(t=>t.name=="Front sight");
  var rear=parts.Where(t=>t.name.StartsWith("Rear aperture")).ToArray();
  string report="";
  foreach(float yaw in new[]{0f,65f,140f}) {
   player.transform.rotation=Quaternion.Euler(0,yaw,0);
   yield return new WaitForSeconds(1.5f);
   var f=gun.aimCamera.WorldToScreenPoint(front.position);
   Vector3 center=Vector3.zero;foreach(var t in rear)center+=t.position;center/=rear.Length;
   var r=gun.aimCamera.WorldToScreenPoint(center);
   Vector2 line=(Vector2)(f-r); Vector2 toCenter=new Vector2(gun.aimCamera.pixelWidth*.5f,gun.aimCamera.pixelHeight*.5f)-(Vector2)f;
   float error=Mathf.Abs(line.x*toCenter.y-line.y*toCenter.x)/line.magnitude;
   report+=$"Yaw {yaw}: sight-line error {error:F3} pixels\n";
   if(error>2 || float.IsNaN(error)){File.WriteAllText("Artifacts/Stage01-aim-check.txt","FAIL\n"+report);EditorApplication.isPlaying=false;yield break;}
  }
  File.WriteAllText("Artifacts/Stage01-aim-check.txt","PASS\n"+report);
  EditorApplication.isPlaying=false;
 }
}}
