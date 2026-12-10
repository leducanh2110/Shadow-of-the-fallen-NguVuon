using UnityEngine;

// Static environmental labels yield to combat UI when the camera moves them beneath it.
[RequireComponent(typeof(CanvasGroup), typeof(RectTransform))]
public sealed class WorldSignVisibility : MonoBehaviour
{
    readonly Vector3[] corners = new Vector3[4];
    Camera viewer;
    RectTransform rectangle;
    CanvasGroup group;
    float restAlpha;
    bool? wasVisible;
    void Start()
    {
        viewer=Camera.main;rectangle=(RectTransform)transform;group=GetComponent<CanvasGroup>();restAlpha=group.alpha;
    }
    void LateUpdate()
    {
        if(viewer==null)return;
        rectangle.GetWorldCorners(corners);
        Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity),max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
        for(int i=0;i<corners.Length;i++)
        {
            Vector2 screen=RectTransformUtility.WorldToScreenPoint(viewer,corners[i]);min=Vector2.Min(min,screen);max=Vector2.Max(max,screen);
        }
        var bounds=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        float scale=Screen.height/180f;
        bool visible=!bounds.Overlaps(new Rect(0,0,Screen.width,18*scale)) &&
            !bounds.Overlaps(new Rect(0,Screen.height-60*scale,110*scale,60*scale)) &&
            !bounds.Overlaps(new Rect(Screen.width-116*scale,Screen.height-28*scale,116*scale,28*scale));
        if(wasVisible==visible)return;
        wasVisible=visible;group.alpha=visible?restAlpha:0;
    }
}
