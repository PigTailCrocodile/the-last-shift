using System;
using System.Collections;
using System.IO;
using System.Linq;
using GameOff.Maps;
using UnityEngine;

namespace GameOff.Editor.Maps
{
    public static class F06FacilityRuntimeValidation
    {
        public static void Start()
        {
            var root=UnityEngine.Object.FindObjectOfType<StationAssemblyRoot>().transform.Find("Map_F06/Facilities");
            var tank=root.GetComponentsInChildren<FacilityProximityFade>().First(f=>f.GetComponent<FacilityAssetInfo>().facilityId=="F06R-tank");
            tank.StartCoroutine(Check(tank));
        }
        static IEnumerator Check(FacilityProximityFade tank)
        {
            var actor=UnityEngine.Object.FindObjectOfType<PlayerMoveRight>();var body=actor.GetComponent<Rigidbody2D>();
            var renderer=actor.GetComponent<SpriteRenderer>();var origin=actor.transform.position;
            bool enabled=actor.enabled,simulated=body.simulated;string error=null;bool complete=false;
            var era=tank.GetComponent<FacilityEraAppearance>();var collider=tank.GetComponent<BoxCollider2D>();
            var size=collider.size;var offset=collider.offset;
            try
            {
                actor.enabled=false;body.simulated=false;
                actor.transform.position=tank.transform.position+new Vector3(-1.7f,.4f,0);
                yield return new WaitForSecondsRealtime(.4f);
                var visual=tank.GetComponent<SpriteRenderer>();
                if(Mathf.Abs(tank.CurrentAlpha-.35f)>.01f||visual.sortingOrder<=renderer.sortingOrder)error="Proximity alpha/order";
                if(!collider.enabled||collider.isTrigger)error="Collider lost during fade";
                era.SetAftermath(false);
                if(visual.sprite!=era.beforeAccident||collider.size!=size||collider.offset!=offset)error="Era replacement changes geometry";
                era.SetAftermath(true);
                tank.enabled=false;if(Mathf.Abs(visual.color.a-1)>.01f)error="Disable fails to restore alpha";
                tank.enabled=true;
                // Drive the real Rigidbody into the tank using physics frames.
                body.simulated=true;body.position=(Vector2)tank.transform.position+new Vector2(-3,.5f);
                for(int i=0;i<45;i++){body.velocity=Vector2.right*3;yield return new WaitForFixedUpdate();}
                body.velocity=Vector2.zero;
                float relative=body.position.x-tank.transform.position.x;
                if(relative> -1.6f||relative< -2.9f)error="Tank collision fails or actor cannot approach: "+relative;
                body.simulated=false;actor.transform.position=new Vector3(78.5f,15.5f,0);
                yield return new WaitForSecondsRealtime(.4f);
                if(Mathf.Abs(tank.CurrentAlpha-1)>.01f)error="Moving away fails to restore opacity";
                complete=true;
            }
            finally
            {
                era.SetAftermath(true);tank.enabled=false;tank.enabled=true;
                body.position=origin;actor.transform.position=origin;body.velocity=Vector2.zero;body.simulated=simulated;actor.enabled=enabled;
                string dir=Path.GetFullPath("../design/station_layouts/F06_equipment");Directory.CreateDirectory(dir);
                File.WriteAllText(dir+"/runtime_validation.txt",complete&&error==null?"PASS: actual Play-mode LateUpdate fades nearby equipment to 35%, above player; colliders remain enabled; before/after appearance switches without geometry changes; disable and moving away restore full opacity; player Rigidbody physically stops at reservoir footprint.":"FAIL: "+(error??"Coroutine stopped unexpectedly"));
            }
        }
    }
}
