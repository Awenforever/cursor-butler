using System;

internal sealed partial class Cat
{
    static int RGB(int c){return c|unchecked((int)0xff000000);}
    static int Blend(int a,int b,double f)
    {
        int w=f<=0?0:f>=1?255:(int)(255*f+.5);
        int iw=255-w;
        int r=((a>>16&255)*iw+(b>>16&255)*w+127)/255;
        int g=((a>>8&255)*iw+(b>>8&255)*w+127)/255;
        int v=((a&255)*iw+(b&255)*w+127)/255;
        return unchecked((int)0xff000000)|(r<<16)|(g<<8)|v;
    }
    const int Siamese=6, Cow=7, Ragdoll=8, Blue=9, Golden=10, Silver=11;
    static readonly int[] Furs={0x181622,0xff9d49,0xfffdf8,0xfff1d8,0xc8cfd8,0xc0906b,0xf5dfc0,0xfffdf9,0xfffaf2,0x768296,0xffdfb0,0xf7f9fc};
    static readonly int[] Marks={0x050505,0xc15b27,0x868a94,0x322b37,0x424855,0x4d3027,0x422d32,0x221f2b,0x6a4a3b,0x525d70,0x9e602e,0x757f90};
    static readonly int[] Irises={0xffcc53,0xffedaf,0x55c8c5,0xe6ba50,0xc1df74,0xcfde78,0x5dcafa,0x88df74,0x48b0fa,0xf5a638,0x5ad67c,0x50d68a};
    static readonly int[] Rims={0x3d364b,0xb4520f,0x716f78,0x844b32,0x384354,0x55301f,0x825f55,0x4f4b5c,0x8a6d5e,0x465062,0x8c5b34,0x667082};
    int fur,stripe,seam,iris,lid,border,pupil,muzzle,peach,apricot,shadeLo,shadeHi;
    V leftEye,rightEye,brow,bodyFwd,bodyAcr;
    double eyeSize,invLen,invHead,velvetHiK,velvetLoK;
    double eyeOpen,eyeRSq,invEyeR,pupilRSq,uNarrowSq,glintSq,glint2Sq,irisX,irisY;
    double yarnCa,yarnSa,invYarnR;
    readonly int[] tailBase=new int[Segments+1];
    readonly double[] legSole=new double[4];

    void Palette()
    {
        fur=RGB(Furs[coat]);stripe=RGB(Marks[coat]);
        iris=RGB(Irises[coat]);seam=RGB(Rims[coat]);
        border=RGB(coat==2?0x827c91:coat==3?0x8b695b:coat==Siamese?0x896760:coat==Cow?0x585364:coat==Ragdoll?0x8b7064:coat==Golden?0x8e6340:coat==Silver?0x6d7688:0xf6f6f3);
        pupil=RGB(coat==0?0x0d0b17:coat==1?0x1d0d04:coat==Siamese||coat==Ragdoll?0x191422:0x241f28);
        muzzle=RGB(coat==4?0xf3f4f5:0xffda9e);
        apricot=RGB(0xf48c45);peach=RGB(0xff918b);
        shadeLo=RGB(coat==0?0x090810:coat==1?0xc96228:coat==2?0xd7d6e6:coat==3?0xd4b6a4:coat==4?0x8f9aad:coat==5?0x8d6347:coat==Cow?0xd5d4e2:coat==Ragdoll?0xdcc8ba:coat==Blue?0x4b5568:coat==Golden?0xd6a468:coat==Silver?0xc9d2df:0xc7a387);
        shadeHi=RGB(coat==0?0x3a3552:coat==2||coat==Cow||coat==Silver?0xffffff:coat==Blue?0xb4c2d8:0xfff9ee);
        lid=coat==0?iris:coat==Siamese||coat==Ragdoll?RGB(0xa5dbfd):coat==Blue?RGB(0x282e3b):RGB(0x36222b);
        velvetHiK=coat==0?.46:coat==2?0:coat==Cow||coat==Silver?.14:coat==Blue?.34:.22;
        velvetLoK=coat==0?.18:coat==2?.30:coat==Blue?.28:coat==Cow?.26:.24;

        eyeSize=5.53+.28*p.spark;
        eyeRSq=eyeSize*eyeSize;
        invEyeR=1.0/eyeSize;
        eyeOpen=Ease.Limit(p.open*(1-1.15*p.happy));
        double pVal=Ease.Bound(p.pupil,-.6,1.0);
        double pr=eyeSize-1.54+.64*pVal;
        pupilRSq=pr*pr;
        double narrow=1+.22*Math.Max(0,-pVal);
        uNarrowSq=narrow*narrow;
        glintSq=(1.84+.36*Math.Max(0,pVal))*Ease.Ramp(eyeOpen,.18,.78);
        glint2Sq=.48*Ease.Ramp(eyeOpen,.34,.86);

        // Keep the socket in the face. Let the pupil lead with a smaller,
        // independent movement inside the iris.
        irisX=Ease.Bound(p.gazeX,-1,1)*.88;
        irisY=Ease.Bound(p.gazeY,-1,1)*.77;
        double turn=irisX*.055;
        double eyeY=1.95+irisY*.61;
        double h=Math.Sqrt(1-eyeY*eyeY/256);
        leftEye=new V(20.8*h*Math.Sin(.485+turn),eyeY,17.2*h*Math.Cos(.485+turn));
        rightEye=new V(20.8*h*Math.Sin(turn-.485),eyeY,17.2*h*Math.Cos(turn-.485));

        // Hoist per-frame body & head frame invariants out of the per-pixel loop!
        brow=body.Transform(back);
        bodyFwd=body.Transform(forward);
        bodyAcr=body.Transform(across);
        invLen=1.0/length;
        invHead=1.0/headSize;
        double yang=beat*2.6;
        yarnCa=Math.Cos(yang);yarnSa=Math.Sin(yang);
        invYarnR=1.0/Math.Max(1,yarnRadius);

        for(int j=0;j<=Segments;j++)
        {
            if(coat==0 || coat==2 || coat==Blue)tailBase[j]=fur;
            else
            {
                double f=(double)j/Segments;
                if(coat==Siamese)tailBase[j]=Blend(RGB(0x916650),stripe,Ease.Ramp(f,0,.56));
                else if(coat==Cow)tailBase[j]=Blend(stripe,fur,Ease.Ramp(f,.76,.90));
                else if(coat==Ragdoll)tailBase[j]=Blend(RGB(0xa6836c),stripe,Ease.Ramp(f,.05,.65));
                else if(coat==Golden)tailBase[j]=Blend(Blend(fur,RGB(0xd29452),.35),stripe,Ease.Ramp(f,.22,.85));
                else if(coat==Silver)tailBase[j]=Blend(fur,stripe,Ease.Ramp(f,.18,.88)*.72);
                else if(coat==3)
                {
                    int tc=Blend(fur,apricot,Ease.Ramp(f,.14,.36));
                    tailBase[j]=Blend(tc,stripe,Ease.Ramp(f,.54,.78));
                }
                else tailBase[j]=f>.855 || Ease.Fraction(f*4.6+.11)<.33?stripe:fur;
            }
        }
    }

    int Velvet(int color,double shade)
    {
        if(shade>0)return velvetHiK==0?color:Blend(color,shadeHi,shade*velvetHiK);
        return Blend(color,shadeLo,-shade*velvetLoK);
    }

    int CalicoBody(double rx,double ry,double rz)
    {
        double u=(rx*bodyFwd.x+ry*bodyFwd.y+rz*bodyFwd.z)*invLen;
        double high=rx*brow.x+ry*brow.y+rz*brow.z;
        double side=rx*bodyAcr.x+ry*bodyAcr.y+rz*bodyAcr.z;
        double wave=.05*Math.Sin(side*.22)+.04*Math.Cos(high*.25);
        double backClip=Ease.Ramp(high,-5.5,4.5);
        double du1=u-.66+wave, dh1=high-7.5, ds1=side-5.5;
        double g1=du1*du1*(1/.18)+dh1*dh1*(1/210.0)+ds1*ds1*(1/260.0);
        double ginger=backClip*Ease.Ramp(g1,1.42,.54);
        double du2=u-.10, dh2=high-2.5, ds2=side-9.0;
        double g2=du2*du2*(1/.09)+dh2*dh2*(1/115.0)+ds2*ds2*(1/135.0);
        double g2v=Ease.Ramp(high,-6.0,2.5)*Ease.Ramp(g2,1.30,.48);
        if(g2v>ginger)ginger=g2v;
        double du3=u-.18-wave, dh3=high-8.0, ds3=side+5.0;
        double c1=du3*du3*(1/.19)+dh3*dh3*(1/215.0)+ds3*ds3*(1/260.0);
        double charcoal=backClip*Ease.Ramp(c1,1.42,.54);
        int col=ginger>0?Blend(fur,apricot,ginger):fur;
        return charcoal>0?Blend(col,stripe,charcoal):col;
    }

    int CowBody(double rx,double ry,double rz)
    {
        double u=(rx*bodyFwd.x+ry*bodyFwd.y+rz*bodyFwd.z)*invLen;
        double high=rx*brow.x+ry*brow.y+rz*brow.z;
        double side=rx*bodyAcr.x+ry*bodyAcr.y+rz*bodyAcr.z;
        double wave=.05*Math.Sin(side*.20)+.04*Math.Cos(high*.24);
        // Keep chest bib and upturned belly snowy white; place organic feathered cow patches across back & flanks.
        double backClip=Ease.Ramp(high,-4.5,5.0);
        // Large iconic black saddle patch across mid-upper back leaning slightly right
        double du1=u-.54+wave, dh1=high-8.5, ds1=side-3.8;
        double g1=du1*du1*(1/.21)+dh1*dh1*(1/225.0)+ds1*ds1*(1/255.0);
        double spot=backClip*Ease.Ramp(g1,1.38,.52);
        // Organic rump/hip patch on the opposite flank (classic Holstein cow balance)
        double du2=u-.06-wave, dh2=high-6.5, ds2=side+6.5;
        double g2=du2*du2*(1/.14)+dh2*dh2*(1/185.0)+ds2*ds2*(1/195.0);
        double s2=Ease.Ramp(high,-5.0,3.5)*Ease.Ramp(g2,1.36,.50);
        if(s2>spot)spot=s2;
        // Cute smaller flank cow spot on left mid-side
        double du3=u-.44, dh3=high-1.5, ds3=side+10.5;
        double g3=du3*du3*(1/.065)+dh3*dh3*(1/95.0)+ds3*ds3*(1/115.0);
        double s3=Ease.Ramp(high,-5.5,2.0)*Ease.Ramp(g3,1.26,.46);
        if(s3>spot)spot=s3;
        return spot>0?Blend(fur,stripe,spot):fur;
    }

    int TrunkCoat(double qx,double qy,double qz)
    {
        if(coat==0 || coat==2 || coat==Blue)return fur;
        double rx=qx-hips.x, ry=qy-hips.y, rz=qz-hips.z;
        if(coat==3)return CalicoBody(rx,ry,rz);
        if(coat==Cow)return CowBody(rx,ry,rz);
        double u=(rx*bodyFwd.x+ry*bodyFwd.y+rz*bodyFwd.z)*invLen;
        double high=rx*brow.x+ry*brow.y+rz*brow.z;
        if(coat==Siamese)
        {
            double saddle=Ease.Ramp(high,-6,16)*Ease.Ramp(u,1.2,-.3);
            return saddle>0?Blend(fur,RGB(0xc99f77),saddle*.68):fur;
        }
        if(coat==Ragdoll)
        {
            // Soft seal-fawn plush saddle along upper back; chest ruff & belly stay snowy white!
            double saddle=Ease.Ramp(high,-1.5,14.5)*Ease.Ramp(u,1.02,.15);
            int fawn=Blend(fur,RGB(0xc8a98e),saddle*.72);
            double spineShade=Ease.Ramp(high,5.0,16.5)*Ease.Ramp(u,.88,.08);
            return spineShade>0?Blend(fawn,RGB(0x92705d),spineShade*.48):fawn;
        }
        if(coat==Golden)
        {
            // Toasted golden-cinnamon shaded tipping along dorsal spine & flanks, creamy-butter belly!
            double tip=Ease.Ramp(high,-2.5,14.0)*Ease.Ramp(u,1.18,-.15);
            int warm=Blend(fur,RGB(0xdc9852),tip*.78);
            double ridge=Ease.Ramp(high,5.5,16.5)*Ease.Ramp(u,1.02,-.05);
            return ridge>0?Blend(warm,stripe,ridge*.52):warm;
        }
        if(coat==Silver)
        {
            // Ethereal chinchilla silver-smoke tipping along upper back, snowy white chest & belly!
            double mist=Ease.Ramp(high,-1.0,15.5)*Ease.Ramp(u,1.15,-.15);
            int silver=Blend(fur,RGB(0xadb7c6),mist*.68);
            double ridge=Ease.Ramp(high,6.5,16.5)*Ease.Ramp(u,1.0,-.05);
            return ridge>0?Blend(silver,stripe,ridge*.44):silver;
        }
        if(u>1.08)return fur;
        if(coat==4&&u<.47)
        {
            double side=rx*bodyAcr.x+ry*bodyAcr.y+rz*bodyAcr.z;
            if(Math.Abs(side)>8)
            {
                double whorl=(u-.03)*length;
                double r=whorl*whorl+(high-1)*(high-1);
                if(r<143)return r<19||(r>58&&r<126)?stripe:fur;
            }
        }
        if(coat==1)
        {
            if(u<= -.17 || u>=.94 || high<=-1.5)return fur;
            double s=(u+.16)*4.25+.06*Math.Sin(high*.36+u*5);
            double t=Ease.Limit((high+1.5)*(1/15.0));
            return Math.Abs(s-Math.Round(s))<.18*Math.Sqrt(t)?stripe:fur;
        }
        if(high<=-5)return fur;
        double mark=u*(coat==4?3:4)+.09*Math.Sin(high*.25);
        return Math.Abs(mark-Math.Round(mark))<.038+.16*Ease.Limit((high+5)*(1/16.0))?stripe:fur;
    }

    int YarnPigment(double qx,double qy,double qz,double shade)
    {
        double rx0=(qx-yarnPos.x)*invYarnR, ry0=(qy-yarnPos.y)*invYarnR, rz0=(qz-yarnPos.z)*invYarnR;
        double lx=rx0*body.side.x+ry0*body.side.y+rz0*body.side.z;
        double ly=rx0*body.up.x+ry0*body.up.y+rz0*body.up.z;
        double lz=rx0*body.nose.x+ry0*body.nose.y+rz0*body.nose.z;
        double ry=ly*yarnCa-lz*yarnSa, rz=ly*yarnSa+lz*yarnCa;
        double g1=Math.Abs(Math.Sin((lx*.86+ry*.50)*13.5));
        double g2=Math.Abs(Math.Sin((ry*.82-rz*.57)*12.0+.7));
        double g3=Math.Abs(Math.Sin((rz*.78+lx*.62)*11.5+1.4));
        double groove=g1<g2?(g1<g3?g1:g3):(g2<g3?g2:g3);
        int pink=RGB(0xff69b4), deep=RGB(0xbe2d59), hi=RGB(0xffd6e6);
        int col=Blend(deep,pink,Ease.Ramp(groove,.10,.38));
        if(shade>0)col=Blend(col,hi,shade*.52);
        else col=Blend(col,deep,-shade*.38);
        return col;
    }

    int Pigment(double qx,double qy,double qz,int id,double shade)
    {
        if(id==Trunk)return Velvet(TrunkCoat(qx,qy,qz),shade);
        if(id>=Tail)return Velvet(tailBase[id-Tail],shade);
        if(id==Skull)
        {
            double dx=qx-head.x, dy=qy-head.y, dz=qz-head.z;
            double tx=(dx*face.side.x+dy*face.side.y+dz*face.side.z)*invHead;
            double ty=(dx*face.up.x+dy*face.up.y+dz*face.up.z)*invHead;
            double tz=(dx*face.nose.x+dy*face.nose.y+dz*face.nose.z)*invHead;
            return Mask(tx,ty,tz,shade);
        }
        if(id==Ear)
        {
            double dx=qx-head.x, dy=qy-head.y, dz=qz-head.z;
            double tx=(dx*face.side.x+dy*face.side.y+dz*face.side.z)*invHead;
            double ty=(dx*face.up.x+dy*face.up.y+dz*face.up.z)*invHead;
            double tz=(dx*face.nose.x+dy*face.nose.y+dz*face.nose.z)*invHead;
            int baseColor=coat==3?(tx<0?stripe:apricot):coat==Cow||coat==Ragdoll?stripe:fur;
            if(coat==Siamese)baseColor=Blend(fur,stripe,Ease.Ramp(ty,7,19));
            else if(coat==Golden)baseColor=Blend(fur,stripe,Ease.Ramp(ty,8,25)*.82);
            else if(coat==Silver)baseColor=Blend(fur,stripe,Ease.Ramp(ty,10,26)*.72);
            if(ty>16 && ty<28.5 && tz>1.7)
            {
                double ax=Math.Abs(tx)-12.4;
                if(Math.Abs(ax)<(28.6-ty)*.34 && ax*ax+(ty-20)*(ty-20)*.23<13)
                    return Blend(baseColor,peach,coat==0?.7:coat==Blue?.48:.64);
            }
            return Velvet(baseColor,shade);
        }
        if(id==Yarn)return YarnPigment(qx,qy,qz,shade);
        // Leg / Tip
        int leg=(id-Leg)&3;
        int lcol=fur;
        V m=mounts[leg], pw=paws[leg];
        double mdx=qx-m.x, mdy=qy-m.y, mdz=qz-m.z;
        double mSq=mdx*mdx+mdy*mdy+mdz*mdz;
        double rootBlend=mSq>=225?0:mSq<=25?1:Ease.Ramp(Math.Sqrt(mSq),15.0,5.0);
        if(coat==Siamese)
        {
            double pdx=qx-pw.x, pdy=qy-pw.y, pdz=qz-pw.z;
            double along=Math.Sqrt(pdx*pdx+pdy*pdy+pdz*pdz);
            double w=Ease.Ramp(along,leg<2?16.5:18.8,7);
            int topFur=rootBlend>0?Blend(fur,TrunkCoat(qx,qy,qz),rootBlend):fur;
            lcol=Blend(Blend(topFur,RGB(0xa87e64),Ease.Ramp(along,23,11)),stripe,w);
        }
        else if(coat==3)
        {
            if(rootBlend>0)lcol=Blend(fur,CalicoBody(qx-hips.x,qy-hips.y,qz-hips.z),rootBlend);
        }
        else if(coat==Cow)
        {
            if(rootBlend>0)lcol=Blend(fur,CowBody(qx-hips.x,qy-hips.y,qz-hips.z),rootBlend);
        }
        else if(coat==Ragdoll||coat==Blue||coat==Golden||coat==Silver)
        {
            // Pure snowy socks on Ragdoll, velvet blue on British Blue, soft shaded root blend on Golden/Silver!
            if(rootBlend>0 && coat!=Blue)lcol=Blend(fur,TrunkCoat(qx,qy,qz),rootBlend*.75);
        }
        else if(coat==1)
        {
            if(rootBlend>0)lcol=Blend(fur,TrunkCoat(qx,qy,qz),rootBlend*.85);
            if(leg>=2)
            {
                double t=(qx-pw.x)*body.up.x+(qy-pw.y)*body.up.y+(qz-pw.z)*body.up.z;
                if(t>5 && t<16 && Math.Abs(t-11)>2 && Math.Abs(t-11)<3.25 && Math.Abs(mdx*body.side.x+mdy*body.side.y+mdz*body.side.z)>4.5)
                    lcol=stripe;
            }
        }
        else if(coat>=4)
        {
            if(rootBlend>0)lcol=Blend(fur,TrunkCoat(qx,qy,qz),rootBlend*.85);
            double pdx=qx-pw.x, pdy=qy-pw.y, pdz=qz-pw.z;
            double d=pdx*pdx+pdy*pdy+pdz*pdz;
            if(d<105 && leg<2)lcol=muzzle;
            else if((d>70 && d<108)||(d>167&&d<220))lcol=stripe;
        }
        if(id>=Tip)
        {
            double sole=legSole[leg];
            if(sole>.12)
            {
                V pc=pawCenters[leg];
                Axes pa=pawAxes[leg];
                double px=qx-pc.x, py=qy-pc.y, pz=qz-pc.z;
                double ly=(px*pa.up.x+py*pa.up.y+pz*pa.up.z)*(1/1.055);
                if(ly<-.9)
                {
                    double lx=(px*pa.side.x+py*pa.side.y+pz*pa.side.z)*(1/1.055);
                    double lz=(px*pa.nose.x+py*pa.nose.y+pz*pa.nose.z)*(1/1.055);
                    double mainPad=lx*lx*(1/6.2)+(lz+.85)*(lz+.85)*(1/3.9);
                    double toeC=lx*lx*(1/1.32)+(lz-3.68)*(lz-3.68)*(1/1.48);
                    double toeL=(lx-2.76)*(lx-2.76)*(1/1.22)+(lz-2.54)*(lz-2.54)*(1/1.34);
                    double toeR=(lx+2.76)*(lx+2.76)*(1/1.22)+(lz-2.54)*(lz-2.54)*(1/1.34);
                    if(mainPad<1||toeC<1||toeL<1||toeR<1)
                    {
                        int pad=coat==0?RGB(0x664e5f):coat==Siamese?RGB(0x7c4e53):coat==Blue?RGB(0x565466):coat==Golden?RGB(0x5c3e34):coat==Silver?RGB(0x585664):RGB(0xff9ea7);
                        double lifted=leg==0?p.wristL:leg==1?p.wristR:0;
                        if(lifted>0)pad=Blend(pad,RGB(0xff9baf),lifted*.90);
                        return Blend(Velvet(lcol,shade),pad,Ease.Ramp(sole,.12,.45));
                    }
                }
            }
        }
        return Velvet(lcol,shade);
    }

    int Markings(double tx,double ty,double tz)
    {
        double x=Math.Abs(tx);
        if(coat==Siamese)
        {
            if(tz<=1)return fur;
            double eye=(x-7.3)*(x-7.3)*(1/110.0)+(ty+.25)*(ty+.25)*(1/84.0);
            double nose=x*x*(1/142.0)+(ty+5)*(ty+5)*(1/114.0);
            double mask=eye<nose?eye:nose;
            double depth=Ease.Ramp(tz,1,10);
            int warm=Blend(fur,RGB(0xb48667),depth*Ease.Ramp(mask,2.35,.72));
            return Blend(warm,stripe,depth*Ease.Ramp(mask,1.64,.36));
        }
        if(coat==2 && tz>0 && ty>0)
        {
            double u=x*(1/7.6);
            if(u<1)
            {
                double v=(.75*tz-.661*ty)*1.25;
                if(v>=-1.8-5.9*Math.Sqrt(4*u*(1-u)) && v<=9.2-11*u*Math.Sqrt(u))return stripe;
            }
        }
        if(coat==3)
        {
            double w=1.4*Math.Sin(.18*tz);
            double dxC=tx+11.5-w, dyC=ty-10.2, dzC=tz+1.5;
            double dChar=dxC*dxC*(1/185.0)+dyC*dyC*(1/115.0)+dzC*dzC*(1/320.0);
            double dxG=tx-11.8-w, dyG=ty-9.6, dzG=tz+.5;
            double dGing=dxG*dxG*(1/195.0)+dyG*dyG*(1/125.0)+dzG*dzG*(1/320.0);
            double kChar=Ease.Ramp(dChar,1.28,.62)*Ease.Ramp(tx,1.5,-3.0);
            double kGing=Ease.Ramp(dGing,1.28,.62)*Ease.Ramp(tx,-1.5,3.0);
            int col=kGing>0?Blend(fur,apricot,kGing):fur;
            return kChar>0?Blend(col,stripe,kChar):col;
        }
        if(coat==Cow)
        {
            // Classic adorable cow-cat / hachiware parted bangs ("八字刘海"):
            // velvet black cap & temples parting cleanly into a snowy inverted-V white blaze between the eyes!
            double frontFade=Ease.Ramp(tz,1.0,8.5);
            double blazeWidth=1.0+Math.Max(0,11.5-ty)*.46;
            double blaze=1.0-frontFade*(1.0-Ease.Ramp(x,blazeWidth,blazeWidth+3.6));
            double crown=Ease.Ramp(ty,5.6-0.24*tz+0.08*x,10.8-0.24*tz+0.08*x)*blaze;
            double backCap=Ease.Ramp(tz,4.5,-4.5)*Ease.Ramp(ty,-4.5,3.5);
            double w=0.9*Math.Sin(.18*tz);
            double dxL=tx+11.4-w, dyL=ty-9.0, dzL=tz-1.0;
            double dL=dxL*dxL*(1/185.0)+dyL*dyL*(1/118.0)+dzL*dzL*(1/310.0);
            double dxR=tx-11.8-w, dyR=ty-8.2, dzR=tz-1.2;
            double dR=dxR*dxR*(1/195.0)+dyR*dyR*(1/128.0)+dzR*dzR*(1/310.0);
            double bangsL=Ease.Ramp(dL,1.30,.58)*blaze;
            double bangsR=Ease.Ramp(dR,1.32,.58)*blaze;
            double k=crown;
            if(backCap>k)k=backCap;
            if(bangsL>k)k=bangsL;
            if(bangsR>k)k=bangsR;
            // Keep lower white muzzle & cheeks super clean
            k*=Ease.Ramp(ty,-2.0,2.6);
            return k>0?Blend(fur,stripe,k):fur;
        }
        if(coat==Ragdoll)
        {
            // Iconic Seal Bicolor Ragdoll: symmetrical warm-chocolate inverted-V mask framing bright blue eyes!
            double frontFade=Ease.Ramp(tz,0.5,8.0);
            double blazeWidth=1.1+Math.Max(0,11.2-ty)*.54;
            double blaze=1.0-frontFade*(1.0-Ease.Ramp(x,blazeWidth,blazeWidth+4.0));
            double crown=Ease.Ramp(ty,5.0-0.22*tz,10.5-0.22*tz)*blaze;
            double backCap=Ease.Ramp(tz,4.0,-4.5)*Ease.Ramp(ty,-4.0,4.0);
            // Soft seal-brown temples sweeping gently around the outer eye edges
            double dx=x-11.2, dy=ty-5.8, dz=tz-2.2;
            double cheekMask=Ease.Ramp(dx*dx*(1/145.0)+dy*dy*(1/115.0)+dz*dz*(1/240.0),1.35,.52)*blaze;
            double k=crown;
            if(backCap>k)k=backCap;
            if(cheekMask>k)k=cheekMask;
            k*=Ease.Ramp(ty,-3.2,2.4);
            int warm=Blend(fur,RGB(0xb48e76),Ease.Limit(k*1.15)*.65);
            return k>0?Blend(warm,stripe,Ease.Ramp(k,.20,.92)):fur;
        }
        if(coat==Blue)return fur;
        if(coat==Golden)
        {
            // Soft warm caramel-gold shaded crown & temples, keeping cheeks & muzzle bright creamy-butter!
            double crown=Ease.Ramp(ty,4.0-0.18*tz,14.5-0.18*tz);
            double backMist=Ease.Ramp(tz,5.0,-4.0)*Ease.Ramp(ty,-5.0,6.0)*.62;
            double k=crown>backMist?crown:backMist;
            int warm=Blend(fur,RGB(0xdc9852),k*.75);
            return k>.25?Blend(warm,stripe,Ease.Ramp(k,.25,1.0)*.48):warm;
        }
        if(coat==Silver)
        {
            // Delicate chinchilla silver-smoke crown & back of head, pure snowy-white face!
            double crown=Ease.Ramp(ty,5.0-0.16*tz,15.0-0.16*tz);
            double backMist=Ease.Ramp(tz,5.0,-4.0)*Ease.Ramp(ty,-5.0,6.0)*.58;
            double k=crown>backMist?crown:backMist;
            int mist=Blend(fur,RGB(0xaeb8c8),k*.65);
            return k>.3?Blend(mist,stripe,Ease.Ramp(k,.3,1.0)*.38):mist;
        }
        if((coat==1||coat>=4)&&tz>5.6)
        {
            if(coat>=4 && ty<-2.4 && tx*tx*(1/72.4)+(ty+7.2)*(ty+7.2)*(1/16.6)<1)return muzzle;
            if(ty>4.8 && (x<.17*(ty-4)||Math.Abs(x-3.68-.2*ty)<.17*(ty-5.6)))return stripe;
            if(x>12.8 && x<20 && Math.Abs(Math.Abs(ty+.18*(x-12.8)+2.4)-2)<1.04)return stripe;
        }
        return fur;
    }

    int Mask(double tx,double ty,double tz,double shade)
    {
        int baseColor=Velvet(Markings(tx,ty,tz),shade);
        if(tz<4.5)return baseColor;
        double ax=Math.Abs(tx);
        V eye=tx>0?leftEye:rightEye;
        double u=(tx-eye.x)*1.035, v=ty-eye.y;
        double rLim=eyeSize+1.0;
        if(Math.Abs(u)<rLim && Math.Abs(v)<rLim)
        {
            if(p.dizzy>.12)
            {
                double d2=u*u+v*v;
                if(d2<eyeRSq)
                {
                    double d=Math.Sqrt(d2);
                    if(Math.Cos(Math.Atan2(v,u)-d*3.05+p.phase*Ease.Tau)>.05)return lid;
                }
            }
            else
            {
                // Lids meet along a curved seam. The pupil stays round under
                // the lid instead of collapsing to a flashing flat stripe.
                double arc=(1.22-2.32*u*u/eyeRSq)*(2*Ease.Ramp(p.happy,.12,.58)-1);
                double seamY=arc*(1-eyeOpen);
                double aperture=eyeSize*eyeOpen+.25;
                double d=u*u+v*v;
                if(eyeOpen<.48&&Math.Abs(u)<eyeSize*.95&&Math.Abs(v-seamY-aperture*.46)<.99)
                    return lid;
                if(eyeOpen>.12&&d<eyeRSq&&Math.Abs(v-seamY)<aperture)
                {
                    // Subtle dark natural eyeliner rim on Golden & Silver Shaded!
                    if((coat==Golden||coat==Silver)&&d>eyeRSq*.80)return RGB(0x2c2832);
                    double x=u-irisX, y=v-irisY;
                    double glow=(x+1.32)*(x+1.32)+(y-1.6)*(y-1.6);
                    if(glow<glintSq || (x-1.45)*(x-1.45)+(y+1.15)*(y+1.15)<glint2Sq)return RGB(0xfffefc);
                    if(x*x*uNarrowSq+y*y>=pupilRSq)return Blend(iris,RGB(0xfff7d7),Ease.Limit(-v*invEyeR)*.60);
                    return pupil;
                }
            }
        }
        if(p.mouth>.08 && ax<6 && ty<-2)
        {
            double y=(ty+6.75)/p.mouth;
            double m=tx*tx*(1/19.0)+y*y*(1/16.0);
            if(m<1)
            {
                if(y>1.55&&Math.Abs(ax-2.25)<.58*(y-1.55))return RGB(0xfff6e6);
                return y<-.35+.12*tx*tx?peach:RGB(coat==0?0xa32a38:0x7c3235);
            }
        }
        if(ty<-.8 && ty>-9 && ax>7.7)
        {
            double d=(ax-12.65)*(ax-12.65)*(1/17.0)+(ty+4.15)*(ty+4.15)*(1/4.5);
            if(d<1)return Blend(baseColor,RGB(0xff8c92),(.36+.46*p.blush)*(1-d*d));
        }
        if(ax<3.5 && ty<-1.5 && ty>-6.7)
        {
            if(ty>-3.95 && ty<-1.96 && ax<(ty+4.08)*.94 && ax<1.65)
                return coat==0||coat==Siamese?RGB(0xfca6a1):coat==Cow||coat==Ragdoll?RGB(0xf29098):coat==Blue?RGB(0x434857):coat==Golden||coat==Silver?RGB(0xd8706e):RGB(0xae625f);
            if(p.mouth<.13&&Math.Abs(ty+4.1+p.smile*.58-.44*(ax-1.5)*(ax-1.5))<.48 && ax<2.94)
                return coat==0||coat==Siamese?RGB(0xf7b6a4):coat==Blue?RGB(0x3a3f4d):RGB(0x673f39);
        }
        return baseColor;
    }
}
