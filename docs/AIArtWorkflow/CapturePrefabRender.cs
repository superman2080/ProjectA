var outPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kira_render.png"); // 저장 위치
var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/03. Prefabs/Player_KiraGirl.prefab");
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var log = new System.Text.StringBuilder();
try {
  var go = (UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, scene);
  go.transform.position = UnityEngine.Vector3.zero; go.transform.rotation = UnityEngine.Quaternion.identity;
  var anim = go.GetComponentInChildren<UnityEngine.Animator>();
  if (anim != null) { log.Append("anim ctrl=" + (anim.runtimeAnimatorController ? anim.runtimeAnimatorController.name : "none") + "; "); anim.Rebind(); anim.Update(0f); anim.Update(0.5f); }
  var b = new UnityEngine.Bounds(go.transform.position + UnityEngine.Vector3.up, UnityEngine.Vector3.zero);
  foreach (var r in go.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>()) b.Encapsulate(r.bounds);
  log.Append("bounds=" + b + "; ");
  var lgo = new UnityEngine.GameObject("L"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lgo, scene);
  var l = lgo.AddComponent<UnityEngine.Light>(); l.type = UnityEngine.LightType.Directional; l.intensity = 1.2f; lgo.transform.rotation = UnityEngine.Quaternion.Euler(30, 160, 0);
  var cgo = new UnityEngine.GameObject("C"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cgo, scene);
  var cam = cgo.AddComponent<UnityEngine.Camera>(); cam.scene = scene;
  cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = new UnityEngine.Color(0.75f,0.75f,0.75f,1);
  cam.fieldOfView = 25; int w = 832, h = 1216;
  float halfH = b.extents.y * 1.08f;
  float dist = halfH / UnityEngine.Mathf.Tan(cam.fieldOfView * 0.5f * UnityEngine.Mathf.Deg2Rad);
  cgo.transform.position = b.center + go.transform.forward * dist; cgo.transform.LookAt(b.center);
  var rt = new UnityEngine.RenderTexture(w, h, 24, UnityEngine.RenderTextureFormat.ARGB32); rt.antiAliasing = 4;
  cam.targetTexture = rt; cam.aspect = (float)w / h; cam.Render();
  UnityEngine.RenderTexture.active = rt; var tex = new UnityEngine.Texture2D(w, h, UnityEngine.TextureFormat.RGB24, false);
  tex.ReadPixels(new UnityEngine.Rect(0,0,w,h),0,0); tex.Apply(); UnityEngine.RenderTexture.active = null;
  System.IO.File.WriteAllBytes(outPath, UnityEngine.ImageConversion.EncodeToPNG(tex));
  UnityEngine.Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
} finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
return log.ToString();
