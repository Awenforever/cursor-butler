using System;

internal static partial class Moves
{
    static V CounterStep(V foot,double angle)
    {
        return new V(foot.x*Math.Cos(angle)-foot.z*Math.Sin(angle),foot.y,
            foot.z*Math.Cos(angle)+foot.x*Math.Sin(angle));
    }
    // The strike is an overlay. A walking kitten can swat without resetting
    // its stride; the other three paws counter-rotate to support the wind-up.
    public static void Swat(ref Posture p,int paw,double t,double facing,double moving)
    {
        bool pair=paw==3;
        int sign=paw==2?-1:1;
        int hand=sign==1?0:1;
        double turn=sign*facing;
        double rear=1-Fade(turn,-.68,.68)*Fade(turn,2.22,1.53);
        double coil=pair?Hold(t,0,.084,.086,.27):.37*Bump(t,.056,.056);
        double up=pair?Fade(t,.07,.238):Fade(t,.012,.212);
        double release=pair?.282:.25;
        double down=Ease.Limit((t-release)/(.4-release));
        down*=down;
        double high=up*(1-down), press=down*(1-Fade(t,pair?.58:.565,.765));
        double wind=pair?-.78*Math.Sin(facing)*Hold(t,.04,.24,.29,.4):sign*.45*rear*high;
        double mass=1-.55*moving;
        double push=Hold(t,.4,.536,.54,.619);
        double shift=pair?0:sign*(-4*high+2*press);
        double arch=high*(pair?13.5:6.5)-4.5*coil;
        p.yaw+=wind*(1-.6*moving);
        p.hips+=new V(0,(pair?-7*Ease.Limit(coil+high):-7*high-1.5*press),
            (pair?3.1:L(1.5,3.5,rear))*high+(pair?5.5:4.5)*press)*mass;
        p.chest+=new V(shift,arch-press*(pair?10:6.5)-push*(pair?.86:.7),
            high*(pair?-14:-12+5*rear)+(pair?-.5*coil:0)+4*press)*(1-.3*moving);
        // Lead with the wrist, then let the head and ears catch up with
        // the shoulders. One small counter-bob follows the landing.
        double headUp=(pair?12:4)*high-6*coil+2.6*Bump(t,.716,.143);
        double load=Fade(t,.275,.446)*(1-Fade(t,pair?.56:.54,.87));
        p.head+=new V(pair?0:-9*sign*high,headUp-load*(pair?16:12)-push*(pair?1.45:1),
            (pair?-14:-11+2.5*rear)*high+(pair?3:2)*load)*(1-.15*moving);
        p.look+=new V(pair?0:sign*((.07-.04*rear)*high+.105*press),
                    pair?.107*coil-.07*high+.28*load:.033*high+.245*load,
                    pair?0:sign*(-(.24+.04*rear)*high+.09*press));
        if(!pair)
        {
            // Transfer weight away from the supporting wrist on impact.
            p.chestTilt+=sign*.174*(high+.67*press);
            p.chest+=new V(0,2.4,-2.9)*press;
        }
        double ear=pair?.18*high+.14*coil+.54*load-.09*Bump(t,.66,.08):.16*high+.46*load-.08*Bump(t,.64,.08);
        p.earL+=ear;p.earR+=ear;
        p.spreadL+=.17*load;p.spreadR+=.17*load;
        // Elastic squash-and-stretch: lengthen at peak windup, compress on impact, rebound softly.
        double squash=Bump(t,.45,.095)*(pair?.085:.055);
        double rebound=Bump(t,.63,.12)*(pair?.034:.022);
        p.scale*=1+(pair?.062:.035)*high-squash+rebound;
        p.spark=Math.Max(p.spark,Ease.Limit((high+press)*.95));
        p.blush=Math.Max(p.blush,.48*Ease.Limit(high+press));
        p.open*=1-.21*coil-.34*Bump(t,.452,.068);
        p.gazeY+=.34*high-.48*press;
        p.look.y+=.066*high;
        p.tiltTip+=sign*.32*Bump(t,.66,.24);
        double tailAction=Hold(t,.29,.46,.59,.83);
        p.tailRise+=pair?-.42*Hold(t,.13,.31,.34,.45)+.44*tailAction:.22*tailAction;
        p.tailSide+=pair?0:sign*(-.19*high+.10*press);
        p.hook+=pair?.42*high:sign*(-.18*high+.28*press);
        double pull=Ease.Limit((t-(pair?.57:.55))/(pair?.43:.45));
        double recoil=7.4*Math.Pow(Lift(pull),1.45);
        double recovery=1-Math.Pow(1-pull,2.3);
        double flare= t<.4?0:Math.Pow(Ease.Limit(1-(t-.4)/.34),1.25);
        for(int i=0;i<4;i++)
        {
            double side=i%2==0?1:-1;
            if(i<2&&(i==hand||pair))
            {
                V start=p.Foot(i);
                V raise=pair?new V(34*side,56,12):new V((24+11*rear)*side,49+5*rear,27-14*rear);
                V contact=new V(side*(pair?7.5:5),0,40);
                // Open the wrists outside the shoulders before lifting them
                // past the cheeks, including when starting from a low stance.
                V tucked=new V(23*side,30,32);
                V takeoff=V.Quad(start,tucked,raise,up)+new V(side*3.6,2.8,5.6)*coil;
                V goal=V.Mix(contact,start,recovery)+V.Y*recoil;
                V sweep=new V((pair?28:22)*side,34,45);
                p.Put(i,V.Quad(takeoff,sweep,goal,down));
                double wrist=Hold(t,pair?.09:.055,.21,release,.38);
                if(i==0)p.wristL=wrist;else p.wristR=wrist;
                double curl=.52*coil+.48*Bump(t,.10,.095)+.08*recoil;
                if(i==0){p.curlFL=curl;p.slapL=flare;}else{p.curlFR=curl;p.slapR=flare;}
            }
            else
            {
                V foot=p.Foot(i);
                V planted=CounterStep(foot,wind);
                if(i<2)planted.z-=press;
                p.Put(i,V.Mix(planted,foot,moving));
            }
        }
    }

    public static Posture Roll(double phase)
    {
        Posture p=Posture.Stand();
        p.pitch=Ease.Tau*phase;
        p.pivot=25.5;
        p.offset.y=2.2*Ease.Smooth(.5+.5*C(phase-.36));
        p.hips=new V(0,27,-14);p.chest=new V(0,30.5,0);
        p.head=new V(0,29.5,18.5);p.look.y=.62;
        p.fl=new V(11,5,5.5);p.fr=new V(-11,5,5.5);
        p.bl=new V(10,6,-11.5);p.br=new V(-10,6,-11.5);
        p.curlFL=p.curlFR=p.curlBL=p.curlBR=1;
        p.Tail(.84,0,.83,0);p.tuck=1;
        p.Ears(1.17,0);
        p.open=1-Hold(Ease.Fraction(phase),.035,.15,.61,.83);
        p.happy=.86*(1-p.open);
        return p;
    }

    public static void Call(ref Posture p,double age,double volume)
    {
        double t=Ease.Limit(age/1.1);
        double voice=Hold(t,.018,.178,.71,.98);
        double lift=voice*(.78+.22*volume)-.12*Bump(t,.035,.051);
        p.hips.y-=1.5*lift;
        p.chest+=new V(0,3,1.5)*lift;
        p.head+=new V(0,6,3)*lift;
        p.look.y-=.335*lift;
        p.look.z+=.033*S(t*2.7-.34)*voice;
        p.earL+=.35*voice;p.earR+=.35*voice;
        p.spreadL+=.28*voice;p.spreadR+=.28*voice;
        p.tailRise=L(p.tailRise,1.15,voice);
        p.bend=L(p.bend,.44,voice);
        p.happy=Hold(t,.048,.144,.79,.96);
        p.mouth=Hold(t,.065,.165,.79,.94)*(.97+.06*S(t*7));
        p.call=Hold(t,.09,.174,.79,.94);
        p.phase=t;
    }
    public static void Carry(ref Posture p,double time,double weight)
    {
        Posture q=p;
        // Playful kitten pounce-crouch: alternating gentle paw batting on the
        // yarn ball, eager rump wiggle, perked ears and excited tail swish.
        double t=time/2.2,sway=S(t),bob=sway*sway;
        double bat=S(time*2.6),batL=Math.Max(0,bat),batR=Math.Max(0,-bat);
        q.hips=new V(2.1*sway,32.5+.8*bob,-20.75+.9*C(t));
        q.chest=new V(-.8*bat,18.0+1.1*bob,11.6-.75*bob);
        q.head=new V(-.9*bat,40.8+1.3*bob,19.8-.75*bob);
        q.hipTilt=.12*sway;
        q.chestTilt=.11*bat;
        q.look=new V(.07*sway,.085+.04*bob,.09*sway);
        q.fl=new V(6.6,12.5+3.6*batL,40+2.2*batL);
        q.fr=new V(-6.6,12.5+3.6*batR,40+2.2*batR);
        q.bl.z-=5;q.br.z-=5;
        q.Tail(1.32+.08*bob,.28*sway,.62,-.14+.28*C(t));
        q.ripple=.22;q.wave=Ease.Tau*t*1.5;
        q.tiltTip=.45*S(t*1.5-.2);
        q.Ears(.20+.06*bob,.16);
        q.open=1-Bump(Ease.Fraction(t),.5,.04);
        q.curlFL=.42+.28*batL;q.curlFR=.42+.28*batR;
        q.spark=.88;q.blush=.56;q.smile=.75;
        q.stretch=1;
        p=Posture.Mix(p,q,.9*weight);
        p.fl=V.Mix(p.fl,q.fl,weight);
        p.fr=V.Mix(p.fr,q.fr,weight);
    }

    public static Posture Wake(double t)
    {
        Posture p=Sleep(0);
        double peek=Fade(t,.01,.128),rise=Fade(t,.18,.338),bow=Fade(t,.34,.5),up=Fade(t,.604,.752);
        double yawn=Hold(t,.37,.44,.51,.59);
        p.snooze=1-Fade(t,0,.05);
        p.head.y+=6.8*peek;p.look=V.Mix(p.look,new V(.45,0,.07),peek);
        p=Posture.Mix(p,Posture.Stand(),rise);
        p.open=Ease.Limit(.52*peek-.45*Bump(t,.175,.042)+.14*rise-.66*bow+.46*up+.54*Fade(t,.865,.935)-.43*Bump(t,.85,.057));
        p.hips.y=L(12,22,Fade(t,.209,.367))+11.5*bow-4.8*up;
        p.hips.z=L(-15,-14,rise)-5.0*bow+2.2*up;
        p.chest=V.Mix(new V(-2,12,5),new V(0,19,7),rise)+new V(0,-7.2,0)*bow;
        p.head=V.Mix(new V(4,p.head.y,24.5),new V(0,39.5,18),rise)+new V(0,-14.0,3.2)*bow;
        p.look.y+=.06*rise-.31*bow;
        p.scale=1+.04*bow*(1-up);
        p.mouth=.62*yawn;
        p.happy=.55*yawn;
        p.blush=.48*yawn;
        p.tailRise=-.17+1.90*Fade(t,.237,.524);
        p.tailSide=1.47*(1-Fade(t,.218,.449));
        p.bend=.98*Fade(t,.21,.419)-.25*Fade(t,.5,.65);
        p.hook=2.44-2.88*Fade(t,.225,.421);
        p.tiltTip=.42*yawn*S(t*14);
        p.fl.z=9+9*rise+22*Fade(t,.32,.502);
        p.fr.z=12+6*rise+22*Fade(t,.32,.502);
        p.fl.y=4*Bump(t,.30,.07)+5*Bump(t,.669,.067);
        p.fr.y=3*Bump(t,.325,.07)+4*Bump(t,.695,.063);
        p.bl.z=p.br.z=L(p.bl.z,-18,rise);
        double open=p.open,mouth=p.mouth,happy=p.happy,blush=p.blush;
        p=Posture.Mix(p,Idle(0),up);
        p.open=open;p.mouth=mouth;p.happy=happy;p.blush=blush;
        double shake=Hold(t,.747,.785,.875,.923)*S(t*16.5+.24);
        p.look.x+=shake*.21;p.look.z+=shake*.25;
        p.earL+=shake*.32;p.earR-=shake*.32;
        p.spreadL+=Math.Abs(shake)*.22;p.spreadR+=Math.Abs(shake)*.22;
        p.head.y+=Bump(t,.766,.132)*2.2;
        return p;
    }


    static double RoundedTurn(double time,double start,double end,double ease)
    {
        // Constant speed through the middle; finite acceleration on both ends.
        double t=Ease.Bound(time-start,0,end-start),d=end-start;
        double w=t<ease?t*t/(2*ease):t>d-ease?d-ease-(d-t)*(d-t)/(2*ease):t-.5*ease;
        return w/(d-ease);
    }
    // One diagonal pair travels while the other keeps its footprints.
    // Work in angles so a varying turn rate cannot drag planted feet.
    static void Prance(ref Posture p,double angle,double total,int steps,double height)
    {
        double phase=steps*Ease.Limit(angle/total);
        if(phase<=0||phase>=steps)return;
        double stride=total/steps;
        V d=p.chest-p.hips;
        V facing=new V(d.x,0,Math.Max(10,d.z)).Unit(V.Z);
        for(int i=0;i<4;i++)
        {
            int first=(i==0||i==3)?0:1;
            double slot=first+2*Math.Floor((phase-first)/2);
            double u=Ease.Limit(phase-slot);
            double bias=first==0?.19:-.19;
            double from=slot<2?0:(slot-.5+bias)*stride;
            double to=slot<0?0:slot>=steps-2?total:(slot+1.5+bias)*stride;
            double mark=L(from,to,Fade(u,.04,.96));
            V home=p.Foot(i)+V.Z*1.8;
            V foot=CounterStep(home,angle-mark)-facing*1.8;
            double lift=Lift(u);
            foot.y=height*lift*lift*(i<2?1:.82);
            if(i<2)foot.z+=4.2*lift*lift;
            p.Put(i,foot);
        }
    }
    public static Posture Purr(double t)
    {
        Posture p=Posture.Stand();
        double wind=Bump(t,.076,.081),up=Hold(t,.087,.179,.795,.948);
        p.yaw=Ease.Tau*RoundedTurn(t,.083,.897,.14);
        double cycle=6*p.yaw/Ease.Tau;
        p.hips.y+=up*(2.3+.8*S(cycle+.03))-2.5*wind;
        p.chest.y+=up*(3.5+.9*S(cycle-.063))-3*wind;
        p.hips.x=-1.3*up*C(cycle);p.chest.x=-p.hips.x;
        p.hipTilt=.07*up*C(cycle);p.chestTilt=-p.hipTilt;
        p.head+=new V(0,up*(5+S(cycle+.06))-4.5*wind,-up);
        p.look=new V(.244*up,-.12*up+.12*wind,.12*up*S(t-.052));
        Prance(ref p,p.yaw,Ease.Tau,12,11);
        p.Tail(.873+.698*Hold(t,.055,.17,.85,.979),0,L(.83,.1,up),-.4-.18*up+.15*up*C(cycle*2));
        p.happy=Hold(t,.08,.16,.9,.98);
        p.hearts=Hold(t,.17,.25,.88,.955);
        p.phase=t*2;
        return p;
    }

    // The tumble has four independent rhythms: spin, wobble, flop and rise.
    // Model the rapid spin with a decelerating angular velocity, not a
    // shortest-path rotation, so a dropped frame cannot reverse it.
    static double SpinAngle(double t)
    {
        return 2*Ease.Tau*RoundedTurn(t,.044,.407,.104)
            -.611*Hold(t,.4,.617,.82,.934);
    }
    public static Posture Stumble(double t)
    {
        Posture p=Posture.Stand();
        double crouch=Fade(t,0,.05),rise=Fade(t,.05,.13),fade=Fade(t,.345,.415),spin=rise*(1-fade);
        double angle=SpinAngle(t);
        p.yaw=angle;
        p.chestTilt=-.106*spin*S(t*9.5-.068);
        p.hips.y-=7*crouch-3*rise+2*fade;
        p.chest.y-=4.2*crouch-3.2*rise+2*fade;
        p.head.y-=9*crouch-6*rise+4*fade;
        p.look=new V(-.24*(crouch-rise),-.03*spin,.12*spin*C(t*12));
        p.Tail(.873-.35*spin,.24*(crouch-rise)-.44*spin,.83-.66*spin,-.39+.8*(crouch-rise)-1.27*spin);
        if(t<.407)Prance(ref p,2*Ease.Tau*RoundedTurn(t,.044,.407,.104),2*Ease.Tau,16,8.5);
        p.dizzy=Fade(t,.135,.178);
        p.phase=t*5.25;
        if(t<.375)return p;
        double wobble=Hold(t,.375,.414,.50,.57);
        p.roll+=wobble*(-.16+.43*Fade(t,.431,.516));
        p.hips.x=p.chest.x=wobble*(2.7-6.7*Fade(t,.433,.511));
        p.head.x=1.32*p.hips.x;
        p.head.y+=wobble*Fade(t,.439,.51);
        double stumble=wobble*Fade(t,.418,.51);
        p.fl+=new V(8.5,11.5,12.5)*stumble;
        p.bl+=new V(4,8,-3)*stumble;
        // Set the supporting forepaw out before tipping onto the shoulder.
        double brace=Fade(t,.401,.48);
        p.fr+=new V(-8,4.5*Bump(t,.437,.036),12)*brace;
        p.tailSide+=.49*wobble*C(t*6+.33);
        p.hook+=1.4*wobble*C(t*5+.82);
        if(t<=.51)return p;
        Posture side=Posture.Stand();
        side.hips=new V(0,1,-10.5);side.chest=new V(0,1,18);
        side.head=new V(0,14,33);side.look=new V(.16,.44,.12);
        side.offset.y=7;side.roll=Math.PI/2;
        side.fl=new V(21,-12,28);side.fr=new V(-20,-18,33);
        side.bl=new V(17,-13,-16);side.br=new V(-17,-13,-13);
        double fall=Ease.Limit((t-.51)/.06);
        p=Posture.Mix(p,side,fall*fall);
        p.head.y+=4*Bump(t,.55,.02);
        p.hips.x+=5.5*Bump(t,.555,.019);
        p.chest.x+=5.5*Bump(t,.555,.019);
        // Keep the toes beyond the shoulder as the weight rolls onto it.
        p.fl.x+=4*Bump(t,.555,.019);
        p.fr.z+=5*Bump(t,.555,.019);
        if(t>.57)
        {
            var flop=Posture.Stand();
            double toes=S(t*15),kick=C(t*13.2);
            flop.offset.y=9+4*Bump(t,.607,.037);
            flop.roll=2.618+.27*Bump(t,.61,.021);
            flop.hips=new V(-10.39,19,-7.5);flop.chest=new V(-10.39,19,20);
            flop.head=new V(-12.39,28,36);flop.look=new V(-.44,1.08,.09);
            flop.fl=new V(13.6,-19,22+2.7*toes);flop.fr=new V(-34.4,-15,22-3*kick);
            flop.bl=new V(15.6,-14,-13-3*toes);flop.br=new V(-28.4,-17.5+kick,-13+2*toes);
            flop.Tail(.44,0,.35*S(t*10-.16),-.96);
            p=Posture.Mix(side,flop,Fade(t,.57,.61));
            if(t>.82)
            {
                Posture crouched=Posture.Stand();
                crouched.hips=new V(4,14,-16.5);crouched.chest=new V(3.5,19,12);
                crouched.head=new V(4,38,21);crouched.offset.y=3.45;crouched.roll=.71;
                crouched.look=new V(.05,.24,.12);
                crouched.fl=new V(14,-5,28);crouched.fr=new V(-17,5,32);
                crouched.bl=new V(15,-5,-17);crouched.br=new V(-12,4,-17);
                double knee=Fade(t,.82,.88);
                p=Posture.Mix(flop,crouched,knee);
                p.hips.y-=3.2*Bump(t,.86,.023);p.chest.y-=3.2*Bump(t,.86,.023);
                p=Posture.Mix(p,Idle(0),Fade(t,.88,.96));
                p.roll=t<.88?p.roll:.71*(1-Fade(t,.875,.931));
                p.look.z+=.13*Bump(t,.92,.045);
            }
        }
        p.yaw=angle;p.dizzy=1-Fade(t,.852,.887);
        p.stars=Hold(t,.536,.58,.865,.896);
        p.phase=t*5.25;
        return p;
    }

    public static Posture Wash(double t)
    {
        Posture p=Sit(t*2.45,false);
        // Each stroke starts and ends beside the muzzle. Lift out around the
        // cheek, fold the ear, then brush down along the surface of the face.
        double active=Hold(t,.035,.165,.86,.975);
        double u=Ease.Fraction(Ease.Limit((t-.145)/.71)*2);
        double lick=Hold(u,0,.105,.16,.30);
        double side=Hold(u,.15,.47,.55,.955);
        double high=Hold(u,.235,.505,.555,.83);
        double reach=Bump(u,.32,.166);
        double brush=Bump(u,.545,.135);
        p.chest.y+=1.3*active;
        p.head+=new V(.65+1.4*high,-3.8-2.8*lick-1.35*high,1.4+.8*lick)*active;
        p.look=V.Mix(p.look,new V(.24-.15*side,.24+.13*lick-.11*high,-.11-.21*high),active);

        // Work in the moving face frame. The normal offset leaves room for
        // the pad, so it passes over the cheek instead of through the eye.
        double az=.155+.98*side, el=-.46+.925*high+.035*lick;
        V n=new V(Math.Sin(az)*Math.Cos(el),Math.Sin(el),Math.Cos(az)*Math.Cos(el));
        V r=Posture.SkullRadii;
        V surface=new V(r.x*n.x,r.y*n.y,r.z*n.z)*1.075;
        V normal=new V(n.x/r.x,n.y/r.y,n.z/r.z).Unit(V.Z);
        Axes face=new Axes(V.X,V.Y,V.Z).Turn(p.look.x,p.look.y,p.look.z);
        V aim=face.Transform(surface+normal*(5.65+5.4*reach-.26*lick));
        double horizontal=Math.Sqrt(p.scale);
        V wrist=p.HeadCenter+new V(aim.x*horizontal,aim.y/p.scale-Posture.AnkleHeight,aim.z*horizontal);
        p.fl=V.Mix(p.fl,wrist,active)+new V(3,0,6)*(4*active*(1-active));
        p.groom=active;
        p.curlFL=(.45+.12*lick-.11*high)*active;
        p.earL+=(.73*brush-.13*Bump(u,.716,.112))*active;
        p.spreadL+=.25*brush*active;
        p.mouth=.46*lick*active;
        p.happy=(.84*high+.34*lick)*active;
        p.open=1-(.97*high+.64*lick)*active;
        p.blush=.62*active;
        p.smile=.78*active;
        p.tiltTip=.48*S(t*2);
        return p;
    }

    public static Posture Knead(double t)
    {
        Posture p=Posture.Stand();
        double active=Hold(t,.012,.18,.82,.99);
        double step=4*Ease.Limit((t-.035)/.93);
        double wave=S(step);
        // A brief double-support beat separates each lift. Keep the moving
        // wrist forward of the chest, then return it to the same footprint.
        double left=Math.Pow(Math.Max(0,wave),1.65),right=Math.Pow(Math.Max(0,-wave),1.65);
        double reachL=Hold(step,.08,.42,3.08,3.42);
        double reachR=Hold(step,.58,.92,3.58,3.92);
        double sway=wave*active,press=(1-C(step*2-.18))*.5*active;
        p.hips=new V(.85*sway,28.5+2.0*active,-17);
        p.chest=new V(-1.65*sway,29.5-4.75*active-1.3*press,13);
        p.head=new V(-1.35*sway,53-5.2*active-1.6*press,22.8-3.1*active);
        p.chestTilt=.13*sway;
        p.hipTilt=-.055*sway;
        p.look=new V(.27*active,.16*active+.04*press,.11*sway);
        p.fl=new V(10+1.15*reachL+left,(6.4+2.2*reachL)*left,17+11.6*reachL+3.2*left);
        p.fr=new V(-10-1.15*reachR-right,(6.4+2.2*reachR)*right,17+11.6*reachR+3.2*right);
        p.curlFL=.50*left;p.curlFR=.50*right;
        p.Tail(.94+.25*active,.15*sway,.74,.36*S(step*.5));
        p.ripple=.13;p.wave=Ease.Tau*t*1.5;
        p.Ears(.14*active,.13*active);
        p.happy=.86*active;
        p.open=1-.86*active;
        p.blush=.76*active;
        p.smile=.90*active;
        p.tiltTip=.46*C(step*.5);
        p.hearts=.50*Hold(t,.18,.30,.75,.90);
        p.phase=t*2;
        return p;
    }

    // Continuous 4-phase feline pounce without any branch discontinuity:
    // low predator crouch -> hind-leg push-off -> true parabolic airborne arc ->
    // front-paws-first cushioned touchdown & spring rebound.
    public static Posture Pounce(double t,double height)
    {
        Posture p=Posture.Stand();
        double coil=Hold(t,0,.13,.20,.30);
        double push=Bump(t,.29,.085);
        double u=Ease.Limit((t-.26)/.52);
        double airArc=4*u*(1-u);
        double loft=Math.Pow(Math.Max(0,airArc),.92);
        double air=Hold(t,.24,.34,.72,.82);
        double ascend=Ease.Ramp(u,.62,0)*air;
        double dive=Ease.Ramp(u,.52,1)*air;
        double frontTouch=Bump(t,.79,.075);
        double land=Bump(t,.84,.085);
        double rebound=Bump(t,.94,.055);
        double wiggle=coil*S(t*13);

        // Smooth vertical lift and spine pitch across all phases
        p.offset.y=height*loft;
        p.pitch=-.19*push*(1-ascend)-.21*ascend+.16*dive+.055*frontTouch;
        p.pivot=18;

        // Spine & head: crouch low -> lift chest on push-off -> stretch in air -> front-first absorb
        p.hips=new V(
            1.6*wiggle,
            28+4.6*coil-1.5*push-2.0*loft-4.2*land,
            -16.5-3.0*coil-2.5*push-5.2*loft-1.2*land);
        p.chest=new V(
            -.6*wiggle,
            29.5-10.5*coil+2.8*push+.8*loft-5.7*frontTouch-4.8*land,
            14-1.6*coil+2.8*push+5.2*loft+1.8*frontTouch);
        p.head=new V(
            -.6*wiggle,
            53-16.2*coil+1.5*push-5.5*loft-7.5*frontTouch-6.5*land,
            23+2.2*coil+4.5*push+8.2*loft+2.0*frontTouch);
        p.hipTilt=.13*wiggle;
        p.look=new V(0,.16*coil-.16*push-.12*ascend+.22*dive+.14*land,.06*wiggle);

        // Front paws: tucked in crouch -> reach up & out on push-off -> extend forward -> touch down FIRST
        double fLift=8*push*(1-ascend)+10*ascend-2.5*dive;
        double fReach=10.4*coil+10*push+19*loft+7.0*frontTouch+3.5*land;
        p.fl=new V(10+1.7*coil-1.5*loft,Math.Max(0,fLift),17+fReach);
        p.fr=new V(-p.fl.x,p.fl.y,p.fl.z);
        p.curlFL=p.curlFR=.12*coil+.28*push+.25*ascend+.12*dive;

        // Hind paws: stay grounded pushing off during launch -> trail sleekly through apex -> swing under AFTER front paws
        double bAir=Hold(t,.30,.40,.75,.85);
        double bBack=-2.2*coil-8.5*push-19*ascend-13*loft+17*dive;
        double bLift=Math.Max(0,4.5*bAir*(1-.65*dive));
        p.bl=new V(10.2-.6*loft,bLift,-17+bBack);
        p.br=new V(-10.2+.6*loft,bLift,-17+bBack);
        p.curlBL=p.curlBR=.24*bAir;

        // Tail: dips low & twitches in crouch -> streams smoothly behind in flight -> lifts gently on recovery
        double tailPitch=L(.92-.66*coil,.24+.22*dive,air);
        double tailSide=.28*wiggle*(1-air);
        double tailCurl=L(.80-.44*coil,.20+.26*loft,air);
        double tailHook=L(.46*S(t*6),.16*S(u*1.5),air);
        p.Tail(tailPitch,tailSide,tailCurl,tailHook);
        p.ripple=.24*air;
        p.wave=-Ease.Tau*u;
        p.tiltTip=.58*coil*S(t*11)*(1-air);

        // Ears, stretch/squash & expression
        p.Ears(.38*coil+.24*push+.22*ascend+.10*dive+.22*land,.26*coil+.16*air+.12*land);
        p.scale=1-.08*coil+.04*push+.10*loft-.085*land+.03*rebound;
        p.spark=Ease.Limit(coil*.85+air*.95+land*.45);
        p.blush=.42*coil+.46*air+.30*land;
        p.smile=.62;

        // Soft front-paw touchdown accent lines right as front paws meet ground
        if(t>=.76&&t<.88)
        {
            double puff=Math.Pow(Ease.Limit(1-(t-.76)/.12),1.4)*.50;
            p.slapL=p.slapR=puff;
        }
        return p;
    }

    // Easter Egg 1: Authentic feline hind-leg ear scratch!
    // Kitten tilts its head down to meet its lifted left hind paw, rapidly scratches
    // the folded ear 5 times while squinting happily, sets foot down, and shakes its head.
    public static Posture EarScratch(double t)
    {
        Posture p=Sit(t*2.4,false);
        double lean=Hold(t,.04,.16,.66,.78);
        double scratch=Hold(t,.16,.24,.62,.70);
        double thump=Math.Sin((t-.18)*Ease.Tau*7.5);
        double kick=Math.Max(0,thump)*scratch;
        double shake=Hold(t,.79,.83,.91,.96)*S((t-.79)*18);

        // Hunch & lean head down-left to meet the lifted hind foot naturally (no leg over-stretch)
        p.hips+=new V(-1.8*lean,1.5*lean,1.5*lean);
        p.chest+=new V(-2.2*lean+.6*kick,-4.2*lean-.8*kick,2.2*lean);
        p.head+=new V(8.5*lean+.9*kick,-12.5*lean-1.2*kick,3.2*lean);
        p.hipTilt=-.22*lean;
        p.chestTilt=-.18*lean+.06*kick;
        p.look=new V(
            -.32*lean+.28*shake,
            .34*lean+.06*kick,
            .48*lean+.06*kick+.36*shake);

        // Support weight steadily on front paws (right front paw slightly wider for balance)
        p.fl=new V(6.5,0,17.5);
        p.fr=new V(-10.5,0,16.5);

        // Lift left hind leg right up to the folded left ear and rapidly thump-scratch!
        V restBL=p.bl;
        V scratchBL=new V(17.5+1.8*kick,25.5+8.5*kick,5.5+4.8*kick);
        p.bl=V.Mix(restBL,scratchBL,lean);
        p.curlBL=(.32+.52*kick)*lean;

        // Fold left ear tightly under the scratching toes, then flop both ears during head shake
        p.earL+=(.88*lean+.18*kick+shake*.38);
        p.earR+=(.14*lean-shake*.38);
        p.spreadL+=.28*lean+Math.Abs(shake)*.34;
        p.spreadR+=Math.Abs(shake)*.34;

        p.Tail(.78-.12*lean,-.45*lean,.75,.48*S(t*8));
        p.tiltTip=.55*lean*S(t*12);
        p.happy=.82*lean;
        p.open=1-.85*lean;
        p.blush=.62*lean;
        p.smile=.78;
        return p;
    }

    // Easter Egg 2: Kitten suddenly spots an invisible floating speck/butterfly overhead,
    // tracks it with big sparkling eyes, rears up to bat at the air twice, then blinks innocently.
    public static Posture PeekBug(double t)
    {
        Posture p=Sit(t*2.6,false);
        double track=Hold(t,.03,.12,.78,.90);
        double rear=Hold(t,.30,.40,.66,.78);
        double bat1=Bump(t,.45,.075);
        double bat2=Bump(t,.59,.075);
        double sweep=S((t-.05)*1.25);

        // Lift chest & gaze upward tracking the imaginary floating butterfly
        p.hips.y+=1.2*rear;
        p.chest+=new V(1.6*sweep*track,6.8*rear,-1.8*rear);
        p.head+=new V(2.4*sweep*track,7.2*rear+1.5*track,-2.2*rear);
        p.chestTilt=.14*sweep*track;
        p.look=new V(
            .38*sweep*track,
            -.38*track-.14*rear,
            .20*sweep*track);
        p.gazeX=.55*sweep*track;
        p.gazeY=-.78*track;

        // Alternating cute upward air-swats with front paws
        V idleL=p.fl,idleR=p.fr;
        V upL=new V(12+3*bat1,34+15*bat1,22+6*bat1);
        V upR=new V(-12-3*bat2,34+15*bat2,22+6*bat2);
        p.fl=V.Mix(idleL,upL,Ease.Limit(rear*.75+bat1));
        p.fr=V.Mix(idleR,upR,Ease.Limit(rear*.75+bat2));
        p.curlFL=(.28+.55*bat1)*Ease.Limit(rear+bat1);
        p.curlFR=(.28+.55*bat2)*Ease.Limit(rear+bat2);

        // Innocent double-blink at the end ("nothing happened!")
        double blinkEnd=Bump(t,.85,.032)+Bump(t,.93,.032);
        p.open=Ease.Limit(1-.92*blinkEnd);
        p.Ears(.26*track+.12*rear,.24*track);
        p.Tail(.75+.25*track,.35*sweep*track,.72,.45*S(t*7));
        p.tiltTip=.58*track*S(t*10);
        p.spark=Ease.Limit(.95*track);
        p.blush=.52*track+.35*rear;
        p.smile=.72;
        p.pupil=.95*track;
        return p;
    }

    // Blissful petting / head-scritches reaction: leans cheek and crown affectionately
    // into the cursor, closes eyes into happy crescents, arches gently with purr breathing,
    // raises a swaying question-mark tail, and emits warm hearts.
    public static Posture Pet(double time,double lean,bool sitting)
    {
        Posture p=sitting?Sit(time*.85,false):Idle(time*.85);
        double sway=S(time*.55);
        double purr=S(time*4.2);
        double tilt=Ease.Bound(lean,-1,1);

        if(sitting)
        {
            p.chest+=new V(1.6*tilt,2.0+.55*purr,1.5);
            p.head+=new V(3.8*tilt+1.0*sway,2.6+.45*purr,2.2);
            p.chestTilt=.14*tilt;
            p.look=new V(-.18*tilt,-.24+.04*purr,.28*tilt+.08*sway);
            p.Tail(.42,2.15+.16*sway,.48,-1.65+.38*S(time*.9));
        }
        else
        {
            p.hips+=new V(-1.0*tilt,1.8+.45*purr,1.2);
            p.chest+=new V(1.8*tilt,3.2+.65*purr,.6);
            p.head+=new V(3.6*tilt+1.0*sway,3.0+.50*purr,1.6);
            p.chestTilt=.15*tilt;
            p.hipTilt=-.08*tilt;
            p.look=new V(-.20*tilt,-.26+.04*purr,.30*tilt+.08*sway);
            p.Tail(1.24,.22*sway,.58,.44*S(time*1.1));
        }
        p.Ears(.24+.04*purr,.28);
        p.tiltTip=.46*S(time*1.3);
        p.scale=1+.024*purr;
        p.happy=.94;
        p.open=.08;
        p.blush=.86;
        p.smile=.96;
        p.hearts=.84;
        p.phase=time*1.15;
        return p;
    }

    // Sudden surprise mini-hop ("Halloween cat" quick arch): brief arched spine,
    // crisp small vertical hop, airplane ears, puffed upright tail, wide hunter pupils,
    // then cushioned landing and quick composed recovery.
    public static Posture Startle(double t)
    {
        Posture p=Posture.Stand();
        double pop=Hold(t,0,.12,.30,.52);
        double hop=Lift(Ease.Limit((t-.05)/.34));
        double land=Bump(t,.44,.09);

        p.offset.y=17*hop;
        p.hips=new V(0,28+6.8*pop-3.5*land,-16.5+4.6*pop);
        p.chest=new V(0,29.5+4.8*pop-4.8*land,14-3.8*pop);
        p.head=new V(0,53-3.5*pop-5.2*land,23+2.8*pop);
        p.look=new V(0,.14*pop,.06*S(t*9)*pop);

        // Paws splay slightly during the crisp startled jump
        p.fl=new V(11.5,6*hop,16.5+3*pop);
        p.fr=new V(-11.5,6*hop,16.5+3*pop);
        p.bl=new V(12.2,5*hop,-15.5-2*pop);
        p.br=new V(-12.2,5*hop,-15.5-2*pop);
        p.curlFL=p.curlFR=p.curlBL=p.curlBR=.35*hop;

        p.Ears(.55*pop+.18*land,.52*pop+.14*land);
        p.Tail(1.48*pop+.87*(1-pop),0,1.25*pop+.83*(1-pop),-.25*pop);
        p.scale=1+.06*hop-.08*land;
        p.open=1.08;
        p.pupil=Ease.Limit(pop*1.1);
        p.spark=Ease.Limit(pop);
        p.blush=.25*pop;
        return p;
    }
}
