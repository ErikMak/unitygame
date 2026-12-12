using UnityEngine;
using UnityEditor;
using System.IO;

public static class UiHoverAssets
{
    [MenuItem("Hanseatic/UI/Bake Arrow Glow")]
    public static void Bake()
    {
        string path="Assets/Art/UI/Resources/Hanseatic/Map/125-26.png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        bool readable=importer.isReadable; importer.isReadable=true;importer.SaveAndReimport();
        var source=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        // 30% of arrow height = 13.2 design pixels; three-times export resolution.
        int pad=60,w=source.width+pad*2,h=source.height+pad*2; float sigma=13.2f*3*.5f;
        var a=new float[w*h];var tmp=new float[w*h];var pixels=source.GetPixels32();
        for(int y=0;y<source.height;y++) for(int x=0;x<source.width;x++) a[(y+pad)*w+x+pad]=pixels[y*source.width+x].a/255f;
        int radius=Mathf.CeilToInt(sigma*3);var weights=new float[radius*2+1];float sum=0;
        for(int i=-radius;i<=radius;i++){float v=Mathf.Exp(-i*i/(2*sigma*sigma));weights[i+radius]=v;sum+=v;}
        for(int i=0;i<weights.Length;i++)weights[i]/=sum;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){float v=0;for(int k=-radius;k<=radius;k++)v+=a[y*w+Mathf.Clamp(x+k,0,w-1)]*weights[k+radius];tmp[y*w+x]=v;}
        var result=new Color[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){float v=0;for(int k=-radius;k<=radius;k++)v+=tmp[Mathf.Clamp(y+k,0,h-1)*w+x]*weights[k+radius];result[y*w+x]=new Color(1,1,1,v);}
        var texture=new Texture2D(w,h,TextureFormat.RGBA32,false);texture.SetPixels(result);texture.Apply();
        File.WriteAllBytes("Assets/Art/UI/Resources/Hanseatic/Map/ArrowGlow.png",texture.EncodeToPNG());Object.DestroyImmediate(texture);
        importer.isReadable=readable;importer.SaveAndReimport();
        AssetDatabase.Refresh();
        var cursor=(TextureImporter)AssetImporter.GetAtPath("Assets/Art/UI/Resources/Hanseatic/PointerCursor.png");
        cursor.textureType=TextureImporterType.Cursor;cursor.alphaIsTransparency=true;cursor.mipmapEnabled=false;cursor.SaveAndReimport();
        Debug.Log("UI_HOVER_ASSETS_READY");
    }
}
