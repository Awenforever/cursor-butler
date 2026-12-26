using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal sealed partial class Cat
{
    SolidBrush shadowBrush;
    int shadowBrushAlpha = -1;
    void Shadow(Graphics g)
    {
        // Soft contact at each foot and a diffuse, height-dependent cast shadow.
        V a=hips, b=chest;
        double l=a.Dot(Axes.Camera.up), r=b.Dot(Axes.Camera.up);
        float x1=(float)(a.x+l*.23),y1=(float)(Axes.Below*(a.Dot(Axes.Camera.nose)+l*.08));
        float x2=(float)(b.x+r*.23),y2=(float)(Axes.Below*(b.Dot(Axes.Camera.nose)+r*.08));
        double alt=Math.Max(0,Math.Min(l,r)-22);
        double shrink=1/(1+alt*.012);
        int shadeA=Math.Max(2,(int)Math.Round(4*shrink));
        if(shadowBrush==null || shadowBrushAlpha!=shadeA)
        {
            if(shadowBrush!=null)shadowBrush.Dispose();
            shadowBrush=new SolidBrush(Color.FromArgb(shadeA,45,32,31));
            shadowBrushAlpha=shadeA;
        }
        var ink=shadowBrush;
        float bx0=Math.Min(x1,x2), by0=Math.Min(y1,y2), bdx=Math.Abs(x1-x2), bdy=Math.Abs(y1-y2);
        float[] fx=new float[4], fy=new float[4];
        bool[] fvis=new bool[4];
        for(int k=0;k<4;k++)
        {
            V foot=paws[k];
            if(foot.Dot(Axes.Camera.up)<=14)
            {
                fvis[k]=true;
                fx[k]=(float)foot.x;
                fy[k]=(float)(Axes.Below*foot.Dot(Axes.Camera.nose));
            }
        }
        bool hasYarn=yarnRadius>2;
        float yx=(float)yarnPos.x, yy=hasYarn?(float)(Axes.Below*yarnPos.Dot(Axes.Camera.nose)):0;
        for(int i=0;i<5;i++)
        {
            float width=(float)((13+i*1.5f)*shrink);
            g.FillEllipse(ink,bx0-width,by0-width*.35f,bdx+width*2,bdy+width*.7f);
            float size=5+i*.9f, sy=size*.4f, s2=2*size, sy2=.8f*size;
            for(int k=0;k<4;k++)
                if(fvis[k])g.FillEllipse(ink,fx[k]-size,fy[k]-sy,s2,sy2);
            if(hasYarn)
            {
                float ys=(float)(yarnRadius*.92+i*1.1);
                g.FillEllipse(ink,yx-ys,yy-ys*.38f,2*ys,.76f*ys);
            }
        }
    }

    static Color FadeColor(Color c,double alpha)
    {
        int a=(int)Math.Round(Ease.Limit(alpha)*c.A);
        return Color.FromArgb(a,c.R,c.G,c.B);
    }

    void DrawSlap(Graphics g,V foot,double power,bool both)
    {
        if(power<=.02)return;
        // Place the comic impact dashes along the ground arc in front of the
        // landing paw, keeping the exact cursor hotspot unobstructed.
        float gx=(float)(foot.x+body.nose.x*4.5);
        float gy=(float)(Axes.Below*(foot.Dot(Axes.Camera.nose)+4.5));
        double spread=1-power;
        double baseAngle=Math.Atan2(body.nose.y*.45+.2,body.nose.x);
        int alpha=(int)Math.Round(235*Ease.Limit(power*1.25));
        Color ink=coat==Siamese?Color.FromArgb(alpha,78,52,55):Color.FromArgb(alpha,32,26,30);
        using(var pen=new Pen(ink,2.05f))
        {
            pen.StartCap=LineCap.Round;
            pen.EndCap=LineCap.Round;
            int count=both?6:5;
            double span=both?2.65:2.35;
            for(int k=0;k<count;k++)
            {
                double u=(double)k/(count-1)-.5;
                double ang=baseAngle+u*span;
                double r0=(both?10.5:7.5)+spread*5.5+(k%2==0?1.1:0);
                double r1=r0+(both?5.6:4.8)+1.8*power;
                float x0=gx+(float)(Math.Cos(ang)*r0);
                float y0=gy+(float)(Math.Sin(ang)*r0*.52);
                float x1=gx+(float)(Math.Cos(ang)*r1);
                float y1=gy+(float)(Math.Sin(ang)*r1*.52);
                g.DrawLine(pen,x0,y0,x1,y1);
            }
        }
        if(power>.35)
        {
            double a=Ease.Ramp(power,.35,.85);
            using(var br=new SolidBrush(Color.FromArgb((int)(165*a),255,214,112)))
            {
                float sx=gx+(float)(Math.Cos(baseAngle-1.2)*(14+spread*6));
                float sy=gy+(float)(Math.Sin(baseAngle-1.2)*(7.5+spread*3));
                g.FillEllipse(br,sx-2.1f,sy-2.1f,4.2f,4.2f);
            }
        }
    }

    void DrawMeow(Graphics g,double alpha)
    {
        if(alpha<=.02)return;
        double pop=.74+.26*Ease.Smooth(alpha)+.095*Ease.Pulse(p.phase,.204,.079);
        float bx=(float)Ease.Bound(head.x+body.nose.x*17,-60,60);
        float by=(float)Ease.Bound(head.y-62,-124,-52)+(float)(Math.Sin(p.phase*Math.PI*2)*1.5);
        int a=(int)Math.Round(250*Ease.Limit(alpha));
        int strokeA=(int)Math.Round(240*Ease.Limit(alpha));

        var state=g.Save();
        g.TranslateTransform(bx,by);
        g.RotateTransform((float)(-3.2+Math.Sin(p.phase*8)*2.75));
        g.ScaleTransform((float)pop,(float)pop);

        using(var fill=new SolidBrush(Color.FromArgb(a,255,253,250)))
        using(var edge=new Pen(Color.FromArgb(strokeA,34,28,34),2.15f))
        {
            // Trailing thought dots pointing toward the cat's head.
            float tx=(float)Ease.Bound((head.x-bx)*.55,-18,18);
            g.FillEllipse(fill,tx*.60f-3.5f,15.5f,7.0f,5.6f);
            g.DrawEllipse(edge,tx*.60f-3.5f,15.5f,7.0f,5.6f);
            g.FillEllipse(fill,tx*.88f-2.2f,23.2f,4.4f,3.8f);
            g.DrawEllipse(edge,tx*.88f-2.2f,23.2f,4.4f,3.8f);

            // Rounded, slightly asymmetric balloon and hand-lettered call.
            using(var path=new GraphicsPath())
            {
                path.AddBezier(-36,0,-35,-12,-19,-14,0,-14);
                path.AddBezier(0,-14,23,-14,36,-10,36,1);
                path.AddBezier(36,1,36,11,22,14,0,13);
                path.AddBezier(0,13,-25,13,-37,10,-36,0);
                path.CloseFigure();
                g.FillPath(fill,path);
                g.DrawPath(edge,path);
            }
            edge.StartCap=edge.EndCap=LineCap.Round;
            edge.LineJoin=LineJoin.Round;
            edge.Width=2.55f;
            g.DrawLines(edge,new[]{new Point(-28,5),new Point(-26,-5),new Point(-22,2),
                new Point(-18,-5),new Point(-17,5)});
            g.DrawLines(edge,new[]{new Point(-7,-6),new Point(-13,-6),new Point(-14,4),new Point(-7,4)});
            g.DrawLine(edge,-13,-1,-9,-1);
            g.DrawEllipse(edge,-4.2f,-6.4f,9.2f,11.3f);
            g.DrawLines(edge,new[]{new Point(8,-5),new Point(10,5),new Point(15,-2),new Point(17,5),new Point(22,-5)});
            g.DrawLine(edge,27.5f,-5.5f,26,1);
            g.DrawLine(edge,25.2f,5,25.7f,5);
        }
        g.Restore(state);
    }

    void DrawSnooze(Graphics g,double alpha)
    {
        if(alpha<=.02)return;
        float ox=(float)(head.x+20);
        float oy=(float)(head.y-22);
        for(int k=0;k<3;k++)
        {
            double u=Ease.Fraction(beat*.32+k/3.0);
            double fade=Ease.Window(u,0,.18,.75,1)*alpha;
            if(fade<=.02)continue;
            float x=ox+(float)(u*15+Math.Sin(u*Math.PI*2)*1.8);
            float y=oy-(float)(u*36);
            float sz=5.6f+(float)(u*5.5);
            int a=(int)Math.Round(195*fade);
            using(var ink=new Pen(Color.FromArgb(a,56,51,63),sz*.19f))
            {
                ink.StartCap=ink.EndCap=LineCap.Round;
                ink.LineJoin=LineJoin.Round;
                float slope=sz*(float)(.15*Math.Sin(9*u));
                g.DrawLines(ink,new[]{new PointF(x,y),new PointF(x+sz*.83f,y+slope),
                    new PointF(x-sz*.06f,y+sz),new PointF(x+sz*.83f,y+sz+slope)});
            }
        }
    }

    static void DrawHeart(Graphics g,float x,float y,float size,Color fill,Color stroke)
    {
        var state=g.Save();
        g.TranslateTransform(x,y);
        using(var path=new GraphicsPath())
        {
            float s=size;
            path.AddBezier(0,s*.9f,-s*1.2f,s*.1f,-s*1.15f,-s*.85f,0,-s*.25f);
            path.AddBezier(0,-s*.25f,s*1.15f,-s*.85f,s*1.2f,s*.1f,0,s*.9f);
            path.CloseFigure();
            using(var br=new SolidBrush(fill))g.FillPath(br,path);
            if(stroke.A>0)
                using(var pen=new Pen(stroke,1.1f))g.DrawPath(pen,path);
        }
        g.Restore(state);
    }

    void DrawHearts(Graphics g,double alpha)
    {
        if(alpha<=.02)return;
        float cx=(float)head.x, cy=(float)head.y-22;
        Color gold=Color.FromArgb(245,232,191,72);
        Color pink=Color.FromArgb(245,255,142,162);
        for(int k=0;k<3;k++)
        {
            double u=Ease.Fraction(p.phase*.55+k*.333);
            double fade=Ease.Window(u,0,.16,.74,1)*alpha;
            if(fade<=.02)continue;
            float side=k==0?-19f:k==1?21f:14f;
            float hx=cx+side+(float)(Math.Sin(u*Math.PI*2+k)*3.5);
            float hy=cy-(float)(u*24)+(k==2?6:0);
            float sz=3.8f+(float)(Math.Sin(u*Math.PI)*2.0);
            Color baseCol=k!=1?pink:gold;
            DrawHeart(g,hx,hy,sz,FadeColor(baseCol,fade),Color.FromArgb((int)(90*fade),255,255,255));
        }
        // Subtle purr vibration arcs flanking the spinning body.
        if(alpha>.5)
        {
            double vib=Ease.Ramp(alpha,.5,.85);
            int a=(int)Math.Round(125*vib);
            float mx=(float)((hips.x+chest.x)*.5);
            float my=(float)((hips.y+chest.y)*.5-2);
            using(var pen=new Pen(Color.FromArgb(a,130,126,134),1.45f))
            {
                pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;
                for(int s=-1;s<=1;s+=2)
                {
                    for(int ring=0;ring<2;ring++)
                    {
                        float r=25f+ring*4.5f;
                        float start=s<0?152f:-28f;
                        g.DrawArc(pen,mx-r,my-r*.82f,2*r,1.64f*r,start,56f);
                    }
                }
            }
        }
    }

    static void DrawStar(Graphics g,float x,float y,float outer,Color fill,Color edge)
    {
        var pts=new PointF[10];
        float inner=outer*.44f;
        for(int i=0;i<10;i++)
        {
            double ang=-Math.PI*.5+i*Math.PI/5.0;
            float r=(i%2==0)?outer:inner;
            pts[i]=new PointF(x+(float)(Math.Cos(ang)*r),y+(float)(Math.Sin(ang)*r));
        }
        using(var br=new SolidBrush(fill))g.FillPolygon(br,pts);
        if(edge.A>0)
            using(var pen=new Pen(edge,.9f))g.DrawPolygon(pen,pts);
    }

    void DrawStars(Graphics g,double alpha)
    {
        if(alpha<=.02)return;
        float cx=(float)(head.x*.65+chest.x*.35);
        float topY=(float)Math.Min(Math.Min(head.y,chest.y),Math.Min(paws[0].y,paws[1].y));
        float cy=Math.Min((float)Math.Min(head.y,chest.y)-22f,topY-12f);
        for(int k=0;k<4;k++)
        {
            double ang=p.phase*2.4+k*Math.PI*.5;
            float sx=cx+(float)(Math.Cos(ang)*22);
            float sy=cy+(float)(Math.Sin(ang)*7.5);
            float depth=.82f+.22f*(float)Math.Sin(ang);
            int a=(int)Math.Round(240*alpha*(.72+.28*Math.Sin(ang)));
            Color fill=Color.FromArgb(a,244,200,66);
            Color rim=Color.FromArgb((int)(a*.55),168,120,24);
            DrawStar(g,sx,sy,4.3f*depth,fill,rim);
        }
    }

    void DrawSpinner(Graphics g,double alpha)
    {
        if(alpha<=.02)return;
        V spot=face.nose.z>.15
            ? head+face.Project(0,6.8,17.2)*headSize
            : head+Axes.Camera.up*26;
        float cx=(float)spot.x, cy=(float)spot.y;
        double phase=Ease.Fraction(beat*1.25);
        const int dots=8;
        for(int k=0;k<dots;k++)
        {
            double ang=k*Ease.Tau/dots-Math.PI*.5;
            double dist=Ease.Fraction(phase-(double)k/dots);
            double weight=Ease.Limit(1-dist*1.15);
            float r=1.15f+.75f*(float)weight;
            float dx=cx+(float)(Math.Cos(ang)*4.8);
            float dy=cy+(float)(Math.Sin(ang)*4.8);
            int bgA=(int)Math.Round((40+105*weight)*alpha);
            int fgA=(int)Math.Round((65+190*weight)*alpha);
            using(var halo=new SolidBrush(Color.FromArgb(bgA,48,42,48)))
                g.FillEllipse(halo,dx-r-.55f,dy-r-.55f,2*(r+.55f),2*(r+.55f));
            using(var dot=new SolidBrush(Color.FromArgb(fgA,255,255,255)))
                g.FillEllipse(dot,dx-r,dy-r,2*r,2*r);
        }
    }

    void DrawYarnThread(Graphics g)
    {
        if(yarnRadius<3)return;
        // Only draw the loose trailing yarn thread when the ball isn't hidden behind the cat's body
        if(yarnPos.z<Math.Max(head.z,chest.z)-12)return;
        float x=(float)yarnPos.x, y=(float)yarnPos.y+(float)(yarnRadius*.68);
        float dir=body.nose.x>=0?1f:-1f;
        float wag=(float)Math.Sin(beat*3.6)*2.4f;
        using(var thread=new Pen(Color.FromArgb(205,190,45,89),1.65f))
        {
            thread.StartCap=LineCap.Round;thread.EndCap=LineCap.Round;
            g.DrawBezier(thread,
                x+dir*4,y,
                x+dir*11,y+6+wag,
                x+dir*15,y-2-wag,
                x+dir*23,y+4+wag*.5f);
        }
    }

    void Accents(Graphics g)
    {
        DrawYarnThread(g);
        if(p.slapL>.02&&p.slapR>.02)DrawSlap(g,(paws[0]+paws[1])*.5,Math.Max(p.slapL,p.slapR),true);
        else
        {
            if(p.slapL>.02)DrawSlap(g,paws[0],p.slapL,false);
            if(p.slapR>.02)DrawSlap(g,paws[1],p.slapR,false);
        }
        if(p.spinner>.02)DrawSpinner(g,p.spinner);
        if(p.snooze>.02)DrawSnooze(g,p.snooze);
        if(p.hearts>.02)DrawHearts(g,p.hearts);
        if(p.stars>.02)DrawStars(g,p.stars);
        if(p.call>.02)DrawMeow(g,p.call);
    }
}
