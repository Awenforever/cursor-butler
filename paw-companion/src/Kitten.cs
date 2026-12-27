using System;

// Desktop-independent input. x and y are pixels relative to the virtual
// desktop. The motion integrator converts to the ground plane exactly once.
internal struct FrameInput
{
    public double time,dt,x,y,width,height,unit;
    public int press,scroll,volume,toy;
    public bool grab,busy,reset,fastRest,toyReaction;
    public string demo;
}

internal sealed partial class Kitten
{
    public readonly Pursuit path=new Pursuit();
    readonly Footwork feet=new Footwork();
    readonly ShakeDetector shakes=new ShakeDetector();
    readonly Random rng=new Random(Guid.NewGuid().GetHashCode());

    public Posture pose;
    public string state;
    public int hit;
    public bool voice,ball;
    public double x,y;
    // rest timeline tunables (companion toy life holds the cat awake in "sit & watch" longer)
    public double restSitAt=1.55, restLieAt=9.0, restSleepAt=12.5;

    Posture body,previous;
    V restAnchor,centerOfPlay,jumpFrom,jumpTo,jumpSlideVel;
    double rest,age,blend,stride,fast,slow,look,blink,pause,lookX,lookY;
    double busyAge,hold,heldTime,releaseTime,quietWheel,rollSpeed,rollPhase,scrollEnergy,step;
    double swatTime,tapDelay,calling=-1,queued,volume,stillTime;
    double earSpring,earVel,prevSpeed,peakCursorSpeed,gaitMix;
    double jumpDuration,jumpHeight,jumpYaw,pounceCooldown;
    double runApproachTime,idleQuirkCooldown,idleQuirkAt;
    double petCharge,petPhase,petLean,startleCooldown,sleepPeek,energy,pupilSmooth;
    double blinkTimer,nextBlink,blinkDur,earTwitchTimer,earTwitchNext;
    int paw,pending,wheelSign,blinkKind,earTwitchSide,activeToy;
    int lastPaw,afterNext;
    double tempo;
    Posture lastStrike,strokeFrom;
    string action,manual,nextDemo;
    int nextDemoPaw;
    double demoAt;
    double duration;
    bool initialized,standing,fastWake,pouncePreview,jumpLaunched,quickRest,petWasSitting;
    bool approachActive,approachWillPounce,idleQuirkTried,idleQuirkPlaying,restRight;

    public void Reset(V point,V pixels,double time)
    {
        path.Reset(point);
        restRight=false;
        restAnchor=point;
        shakes.Clear(pixels,time);
        feet.Reset();
        action=state="idle";
        manual=nextDemo="";
        nextDemoPaw=0;demoAt=0;
        rest=age=stride=fast=slow=look=blink=pause=lookX=lookY=0;
        busyAge=hold=heldTime=releaseTime=quietWheel=rollSpeed=rollPhase=scrollEnergy=step=0;
        swatTime=tapDelay=queued=volume=duration=stillTime=0;calling=-1;
        earSpring=earVel=prevSpeed=peakCursorSpeed=gaitMix=0;
        jumpFrom=jumpTo=point;jumpSlideVel=new V();jumpDuration=.58;jumpHeight=44;jumpYaw=path.yaw;pounceCooldown=0;
        runApproachTime=0;idleQuirkCooldown=6;idleQuirkAt=0;
        petCharge=petPhase=petLean=startleCooldown=sleepPeek=pupilSmooth=0;energy=.85;
        blinkTimer=0;nextBlink=2.6;blinkDur=.18;blinkKind=0;
        earTwitchTimer=0;earTwitchNext=3.8;earTwitchSide=1;
        paw=pending=lastPaw=afterNext=0;
        tempo=1;
        blend=1;
        standing=fastWake=pouncePreview=jumpLaunched=petWasSitting=approachActive=approachWillPounce=idleQuirkTried=idleQuirkPlaying=ball=voice=false;
        previous=pose=body=Moves.Idle(0);
        initialized=true;
    }

    static bool OrientedRest(string name)
    {
        return name=="sit"||name=="loading"||name=="lieDown"||name=="sleep"||
            name=="wash"||name=="knead"||name=="earScratch"||name=="peekBug"||
            name=="wake"||name=="pet";
    }
    void Change(string next,double seconds,bool replay=false)
    {
        if(action==next&&!replay)return;
        if(OrientedRest(next)&&!OrientedRest(action))restRight=path.yaw>.06;
        bool gaitShift=(action=="walk"&&next=="run")||(action=="run"&&next=="walk");
        if(gaitShift)
        {
            // Keep locomotion live through the continuous Walk->Trot->Gallop blendspace
            // instead of crossfading from a frozen snapshot!
            action=next;
            return;
        }
        previous=body;
        action=next;age=0;
        blend=Math.Max(seconds,.25*Math.Abs(previous.groom));
        if(next=="walk"||next=="run")
        {
            stride=feet.AlignStride(next=="run",body);
            gaitMix=next=="run"?1:0;
        }
        if(next=="roll")rollPhase=rollSpeed=quietWheel=scrollEnergy=0;
        if(next=="wake"||next=="roll"||next=="purr360"||next=="spinFall"||next=="pounce"||next=="earScratch"||next=="peekBug"||next=="startle")
            feet.Reset();
    }

    static int PawKey(string name)
    {
        return name=="pawLeft"?1:name=="pawRight"?2:name=="pawBoth"?3:0;
    }

    void StartPounce(V targetPoint,bool preview)
    {
        pouncePreview=preview;
        jumpLaunched=false;
        jumpFrom=path.center;
        // Carry a gentle fraction of current running velocity into the crouch brake
        V cv=path.ChaseVelocity;
        double cvLen=cv.Length;
        jumpSlideVel=preview||cvLen<1?new V():cv*(Math.Min(240,cvLen*.45)/cvLen);
        if(preview)
        {
            jumpYaw=path.yaw;
            jumpTo=path.center;
            jumpDuration=.66;
            jumpHeight=44;
        }
        else
        {
            V delta=targetPoint-path.center;
            jumpYaw=Math.Atan2(delta.x,delta.z);
            V goal=targetPoint-Pursuit.Forward(jumpYaw)*Pursuit.Radius;
            V spanVec=goal-jumpFrom;
            double vis=Pursuit.Visible(spanVec);
            double maxSpan=380;
            if(vis>maxSpan)goal=jumpFrom+spanVec*(maxSpan/vis);
            jumpTo=goal;
            double span=Pursuit.Visible(jumpTo-jumpFrom);
            jumpDuration=Ease.Bound(.54+span*.00028,.56,.66);
            jumpHeight=Ease.Bound(38+span*.036,38,52);
        }
        path.pivoting=false;
        Change("pounce",preview?.15:.08);
        age=0;
    }

    // The panel and the desktop use the same animation-only command stream.
    // A new request wins over a queued preview. Let folded poses open before
    // applying an overlay (a swat or a meow) that needs an upright body.
    void PrepareDemo(ref FrameInput f)
    {
        if(!string.IsNullOrEmpty(f.demo))
        {
            nextDemo="";nextDemoPaw=0;
            idleQuirkPlaying=false;petCharge=0;
            if(PawKey(f.demo)==0)
            {
                paw=pending=hit=lastPaw=afterNext=0;
                calling=-1;queued=0;
            }
            if(action=="roll"||action=="wake"||action=="pounce"||action=="purr360"||
               action=="spinFall"||action=="startle"||action=="pet"||action=="knead"||body.groom!=0||
               ((action=="sleep"||action=="lieDown")&&f.demo!="wake"))
            {
                nextDemo=f.demo;f.demo="";
                manual="";path.pivoting=false;pause=rest=0;standing=false;
                pouncePreview=jumpLaunched=false;
                Change("idle",.19,true);
                demoAt=f.time+blend;
            }
        }
        else if(f.press!=0||f.scroll!=0||f.grab||f.volume!=0)
        {
            nextDemo="";nextDemoPaw=0;
        }
        else if(nextDemo!=""&&f.time>=demoAt)
        {
            f.demo=nextDemo;nextDemo="";
        }
        if(f.demo=="swats3"){nextDemoPaw=1;demoAt=f.time;}
        if(nextDemoPaw!=0&&f.time>=demoAt)
        {
            f.demo=nextDemoPaw==1?"pawLeft":nextDemoPaw==2?"pawRight":"pawBoth";
            nextDemoPaw=nextDemoPaw==3?0:nextDemoPaw+1;
            demoAt=f.time+.46;
        }
    }

    void Demo(ref FrameInput f,V point)
    {
        string name=f.demo;
        if(string.IsNullOrEmpty(name))return;
        manual="";
        int hand=PawKey(name);
        if(hand!=0){f.press=hand;return;}
        if(name=="meow"){f.volume=1;return;}
        if(name=="roll"){f.scroll=120;return;}
        if(name=="pounce")
        {
            manual="pounce";
            duration=.66;
            StartPounce(point,true);
            return;
        }
        if(name=="purr360"||name=="spinFall")
        {
            centerOfPlay=point;
            Change(name,.19,true);
            age=0;
            path.pivoting=false;
            return;
        }
        manual=name;
        duration=name=="wake"?2.8:name=="wash"?2.45:name=="knead"?2.65:
            name=="earScratch"?2.35:name=="peekBug"?2.75:name=="startle"?.58:
            name=="lieDown"?2.1:name=="sleep"?4.3:name=="stretch"?2.4:3;
        fastWake=false;
        Change(name=="stretch"?"idle":name,name=="sit"?.34:name=="wake"?.32:.18,true);
        age=0;
    }

    void TrackGait(double dt)
    {
        bool run=action=="run",walking=action=="walk";
        double speed=path.curb;
        // Start trotting before the walk has to slide its planted feet.
        double targetMix=Ease.Ramp(speed,130,265);
        gaitMix=Ease.Mix(gaitMix,targetMix,Ease.Follow(targetMix>gaitMix?10:9,dt));
        slow=speed<9?slow+dt:0;
        if(gaitMix>.40)Change("run",0);
        else if((run&&gaitMix<.22)||(!run&&!walking&&speed>18)||path.pivoting)Change("walk",.16);
        else if(!run&&(!walking||slow>.06))Change("idle",.20);
    }
    Posture Gait(double dt,bool run)
    {
        bool demo=manual=="walk"||manual=="run";
        double g=demo?(run?1:0):gaitMix;
        double length=Ease.Mix(40,100,g);
        double target=length*Ease.Mix(2.4,2.9,g);
        double stretch=demo?1:Ease.Bound(path.speed/target,1,Ease.Mix(1.22,1.32,g)+.42*Math.Pow(Math.Sin(path.yaw),4));
        double v=path.travel.Dot(Pursuit.Forward(path.yaw));
        double rate=demo?target/length:v/(length*stretch);
        double minRate=Ease.Mix(-3.5,1.6,Ease.Ramp(g,.35,.85));
        double maxRate=Ease.Mix(3.6,4.6,g);
        rate=Ease.Bound(rate,minRate,maxRate);
        stride=Ease.Fraction(stride+dt*rate);
        return Moves.Locomotion(g,stride,length*stretch);
    }

    void Tap(int button,double dt)
    {
        hit=0;
        tapDelay+=dt;
        if(button!=0)
        {
            if(paw==0)
            {
                paw=button;swatTime=0;tempo=1;
            }
            else if(tapDelay<.039 && swatTime<.20 && paw!=button && (button|paw)==3)
                paw=3;
            else
            {
                // Only buffer a short flourish; never spend seconds replaying
                // stale clicks after a burst. Let distinct buttons alternate.
                if(pending==0)pending=button;
                else afterNext=button;
                tempo=Ease.Bound(.34/Math.Max(.08,tapDelay),1.45,3.6);
            }
            tapDelay=0;
        }
        if(paw==0)return;
        if(pending!=0 && swatTime>=.54)
        {
            // The previous contact becomes the starting point for the next
            // stroke, so a double tap doesn't teleport back to a standing paw.
            lastPaw=paw;strokeFrom=lastStrike;
            paw=pending;pending=afterNext;afterNext=0;swatTime=0;
        }
        double old=swatTime;
        double rate=pending!=0?tempo:swatTime<.4?Math.Min(tempo,2.45):1;
        swatTime+=dt/(paw==3?.52:.42)*(swatTime>=.4?1.25:1)*rate;
        if(old<.4 && swatTime>=.4)hit=paw;
        if(swatTime>=1&&pending==0&&hit==0)
        {
            paw=lastPaw=0;swatTime=0;
        }
    }

    void Strike(ref Posture p,V point,double weight)
    {
        Posture prior=p;
        double t=hit!=0?.4:swatTime;
        Moves.Swat(ref p,paw,t,path.yaw,weight);
        // In a burst the paws alternate faster than the heavy torso can
        // follow. Stay low between beats but keep the full contact timing.
        if(lastPaw!=0)
        {
            double quick=Ease.Ramp(tempo,1.45,3.3)*Ease.Ramp(t,.96,.52);
            if(quick>0)
            {
                p.head=V.Mix(p.head,prior.head-V.Y*7,.62*quick);
                p.chest=V.Mix(p.chest,prior.chest-V.Y*4,.58*quick);
                p.hips=V.Mix(p.hips,prior.hips-V.Y*3,.54*quick);
                p.look.z=Ease.Mix(p.look.z,prior.look.z,.5*quick);
                p.scale=Ease.Mix(p.scale,prior.scale,quick*.7);
                p.fl.y*=1-.24*quick;
                p.fr.y*=1-.24*quick;
            }
        }
        V forward=Pursuit.Forward(path.yaw);
        V side=Pursuit.Right(path.yaw);
        // Close larger gaps with a short, planted step instead of stretching
        // the foreleg. The pad sits 1.8 units beyond the wrist on the ground.
        double scale=Math.Sqrt(p.scale);
        V contact=forward*41.8+side*(paw==3?0:paw==1?5:-5);
        V delta=point-path.center-contact/scale;
        double gap=delta.Length;
        if(gap>8)
        {
            double amount=Math.Min(gap-8,32)*Ease.Window(t,.075,.40,.51,.96);
            p.offset+=delta*(amount/gap);
            double reach=Ease.Ramp(amount,0,26);
            p.chest.z+=reach*4;
            p.head.z+=reach*3.4;
            p.hips.y-=reach*2;
            p.tailRise+=reach*.14;
        }
        V offset=(point-path.center-p.offset)*scale-contact;
        offset*=Math.Min(1,10/Math.Max(.1,offset.Length))*Ease.Window(t,.22,.40,.55,.83);
        V correction=new V(offset.Dot(side),0,offset.Dot(forward));
        if(paw!=2)p.fl+=correction;
        if(paw!=1)p.fr+=correction;
        if(lastPaw!=0&&t<.23)
            p=Posture.Mix(strokeFrom,p,Ease.Ramp(t,0,.23));
        lastStrike=p;
    }


    void Aim(ref Posture p,double dt,double weight)
    {
        V aim=path.cursor+path.velocity*.12-path.center;
        double yaw=Ease.Delta(Math.Atan2(aim.x,aim.z)-path.yaw);
        V ray=path.cursor-path.center;
        double watch=(action=="sit"||action=="idle")&&!path.pivoting?
            Ease.Ramp(Pursuit.Visible(ray),88,52)*Ease.Ramp(path.speed,85,12):0;
        // When a pointer crosses the face, its projection on the floor can
        // jump by pi. Let the eyes track it in screen space instead.
        double front=Ease.Bound(-path.yaw,-1.12,1.12);
        double nearTurn=Ease.Bound(front*.74+ray.x*.016-p.look.x,-.85,.85);
        double above=Ease.Ramp(ray.z*Axes.Below,4,-42);
        double gaze=Ease.Mix(Ease.Bound(yaw,-.78,.78),nearTurn,watch*above);
        double nod=watch*Ease.Bound((ray.z*Axes.Below-10)*.0055,-.34,.16);
        double attention=Ease.Follow(12,dt);
        look=Ease.Mix(look,gaze,attention);
        double targetX=Ease.Mix((gaze-look)*2.1+.35*look,ray.x*.023,watch);
        lookX=Ease.Mix(lookX,Ease.Bound(targetX,-1,1),Ease.Follow(26,dt));
        double targetY=Ease.Mix((aim.Length-42)*.013,-.46+1.3*above,watch);
        lookY=Ease.Mix(lookY,Ease.Bound(targetY,-.8,.85),Ease.Follow(23,dt));
        p.look.x=Ease.Bound(p.look.x+look*weight,-1.05,1.05);
        p.look.y+=nod*weight;
        p.gazeX+=lookX*weight;p.gazeY+=lookY*weight;
    }
    void OverlayVoice(int key,double dt)
    {
        voice=false;
        if(key!=0)queued=key;
        if(queued!=0&&action!="spinFall"&&action!="purr360"&&action!="roll"&&action!="wake")
        {
            volume=queued==-2?.2:queued<0?.57:1;
            calling=0;voice=true;queued=0;
            if(Math.Cos(path.yaw)<.15 && path.screenSpeed<30)
                path.Pivot(path.yaw>=0?.78:-.78,330/Pursuit.Radius);
        }
        if(calling>=0)
        {
            calling+=dt;
            if(calling>1.1)calling=-1;
        }
    }
    static V Plane(V raw,double unit)
    {
        return new V(raw.x/unit,0,raw.z/(unit*Axes.Below));
    }

    void Direct(ref FrameInput f,V pixels,V point,double dt)
    {
        double unit=f.unit>0?f.unit:1;
        double curCatX=path.center.x*unit;
        double curCatY=path.center.z*unit*Axes.Below;
        double hoverX=(pixels.x-curCatX)/unit;
        double hoverY=(pixels.z-(curCatY-24*unit))/unit;
        double hoverDist=Math.Sqrt(hoverX*hoverX+hoverY*hoverY);
        // Track the moving head and shoulders, excluding the strip under
        // the feet crossed by the cursor in ordinary horizontal travel.
        Axes view=Axes.Camera.Turn(pose.yaw,pose.pitch,pose.roll);
        V fur=view.Transform(V.Mix(pose.chest,pose.head,.85))+Axes.Camera.Transform(pose.offset);
        double dx=hoverX-fur.x,dy=hoverY-24-fur.y;
        double headGap=dx*dx/(26*26)+dy*dy/(25*25);
        double backGap=hoverX*hoverX/(35*35)+(hoverY+7)*(hoverY+7)/(19*19);
        double touch=Math.Min(headGap,backGap);
        bool inPetZone=touch<=1, inPetExit=touch<=1.92;
        double visibleGap=Pursuit.Visible(point-path.center);
        double restMove=Pursuit.Visible(point-restAnchor);

        bool eventNow=f.grab||f.press!=0||f.scroll!=0||f.volume!=0;
        bool restingSleep=action=="sleep"||action=="lieDown";
        // Close-range personal deadzone: when cursor moves smoothly into/around the kitten's
        // immediate space (e.g. reaching over to pet its head), hold the body still and track
        // with eyes/head instead of dodging or backing away, while still letting a walking cat
        // finish approaching a distant stopped cursor!
        bool atRest=action=="idle"||action=="sit"||restingSleep||action=="pet";
        bool inDeadzone=!f.fastRest&&!eventNow&&!idleQuirkPlaying&&atRest&&(
            (inPetZone&&path.screenSpeed<560)||
            (hoverY<26&&hoverY>-49&&Math.Abs(hoverX)<40&&path.screenSpeed<420)||
            (visibleGap<path.RestRadius+16&&restMove<15&&path.screenSpeed<180));
        bool sitWatch=!f.fastRest&&(action=="sit"||action=="loading")&&!eventNow&&!idleQuirkPlaying&&visibleGap<96;
        bool moved=f.fastRest?restMove>2.5:(restingSleep?(!inPetZone&&restMove>34):(!sitWatch&&!inDeadzone&&restMove>2.5));
        // Tiny accidental mouse nudge while sleeping triggers a lazy ear-twitch & eye-slit peek without yanking awake!
        if(!f.fastRest&&restingSleep&&!eventNow&&restMove>2.5&&restMove<=34&&path.screenSpeed>12)
            sleepPeek=1;
        sleepPeek=Math.Max(0,sleepPeek-dt*1.15);
        startleCooldown=Math.Max(0,startleCooldown-dt);

        if(moved||eventNow)
        {
            restAnchor=point;
            if(action!="roll")path.pivoting=false;
            if(action!="pounce"&&action!="startle")manual="";
            if(idleQuirkPlaying)
            {
                idleQuirkPlaying=false;
                Change("idle",.15);
            }
            if(restingSleep&&f.scroll==0)
            {
                fastWake=true;
                shakes.Clear(pixels,f.time);
                Change("wake",.3);
            }
        }
        pounceCooldown=Math.Max(0,pounceCooldown-dt);
        idleQuirkCooldown=Math.Max(0,idleQuirkCooldown-dt);
        peakCursorSpeed=Math.Max(path.screenSpeed,peakCursorSpeed*Math.Exp(-dt*4.5));
        busyAge=f.busy?busyAge+dt:0;
        Demo(ref f,point);
        if(manual!=""&&age>=duration)
        {
            if(manual=="sleep"){fastWake=false;Change("wake",.15);}
            manual="";
            if(idleQuirkPlaying)
            {
                idleQuirkPlaying=false;
                Change("sit",.24);
            }
        }
        bool pouncing=action=="pounce";
        bool startling=action=="startle";
        bool playing=action=="spinFall"||action=="purr360";
        // Gentle petting / head-scritch detector: stroking slowly over the kitten's head/back
        // melts it into a blissful purr; deadzone keeps the kitten still while your cursor approaches!
        bool canPet=!f.fastRest&&(atRest||idleQuirkPlaying)&&!eventNow&&paw==0&&
            calling<0&&shakes.Count<2&&(manual==""||idleQuirkPlaying);
        bool stroking=canPet&&(action=="pet"?inPetExit:inPetZone)&&path.screenSpeed>=12&&path.screenSpeed<=(action=="pet"?560:480);
        if(stroking)
        {
            petCharge=Math.Min(1.5,petCharge+dt*3.4);
            double sideLocal=(point-path.center).Dot(Pursuit.Right(path.yaw))/22.0;
            petLean=Ease.Mix(petLean,Ease.Bound(sideLocal,-1,1),Ease.Follow(8,dt));
        }
        else
        {
            double decay=action=="pet"&&canPet&&inPetExit?.75:2.8;
            petCharge=Math.Max(0,petCharge-dt*decay);
        }
        if(action!="pet"&&petCharge>=.65&&canPet)
        {
            petWasSitting=action=="sit"||action=="lieDown"||action=="sleep";
            idleQuirkPlaying=false;
            manual="";
            petPhase=0;
            path.pivoting=false;
            Change("pet",.20);
        }
        if(action=="pet")
        {
            petPhase+=dt;
            if(petCharge<=.10||!canPet)
                Change(petWasSitting?"sit":"idle",.26);
        }
        bool petting=action=="pet";
        // Rare authentic startled mini-hop when cursor darts straight onto a resting kitten at extreme speed
        if(!f.fastRest&&!playing&&!pouncing&&!petting&&!startling&&startleCooldown<=0&&!eventNow&&
            (action=="idle"||action=="sit"||action=="lieDown"||(action=="walk"&&age<.20))&&
            hoverDist<32&&path.screenSpeed>1850&&manual==""&&shakes.Count<2)
        {
            startleCooldown=12.0;
            petCharge=0;
            path.pivoting=false;
            Change("startle",.05);
            age=0;
            startling=true;
        }
        if(startling&&age>=.58)
        {
            Change("idle",.18);
            startling=false;
        }
        if(playing||pouncing||petting||stroking||startling||f.scroll!=0||f.grab||manual!="")shakes.Clear(pixels,f.time,.16);
        int shake=shakes.Push(pixels,f.time);
        if(shake>0&&!playing&&!pouncing&&!petting&&!startling)
        {
            Change(shake==2?"spinFall":"purr360",.14);
            centerOfPlay=Plane(shakes.Middle,f.unit);
            path.pivoting=false;
            playing=true;
        }
        if(action=="spinFall"&&age>=3.6 || action=="purr360"&&
            (age>=2.6 || Pursuit.Visible(point-centerOfPlay)>175 || f.press!=0||f.grab))
        {
            Change("idle",.18);
            playing=false;
            releaseTime=.25;
        }
        if(pouncing)
        {
            double u=Ease.Limit(age/Math.Max(.1,jumpDuration));
            if(!pouncePreview)
            {
                if(u<.26)
                {
                    // Gentle braking slide into hunter crouch (no sudden dead freeze!)
                    double slideDecay=1-u/.26;
                    path.center+=jumpSlideVel*(slideDecay*dt);
                    V delta=point-path.center;
                    if(delta.Squared>4)jumpYaw=Math.Atan2(delta.x,delta.z);
                }
                else if(u<=.78)
                {
                    if(!jumpLaunched)
                    {
                        jumpLaunched=true;
                        jumpFrom=path.center;
                        V delta=point-jumpFrom;
                        if(delta.Squared>4)jumpYaw=Math.Atan2(delta.x,delta.z);
                        V goal=point-Pursuit.Forward(jumpYaw)*Pursuit.Radius;
                        V spanVec=goal-jumpFrom;
                        double vis=Pursuit.Visible(spanVec);
                        if(vis>380)goal=jumpFrom+spanVec*(380/vis);
                        jumpTo=goal;
                    }
                    else if(u<.52)
                    {
                        // Subtle aim correction only in early ascent; stay ballistic afterward
                        V delta=point-jumpFrom;
                        double liveYaw=delta.Squared>4?Math.Atan2(delta.x,delta.z):jumpYaw;
                        V liveGoal=point-Pursuit.Forward(liveYaw)*Pursuit.Radius;
                        V spanVec=liveGoal-jumpFrom;
                        double vis=Pursuit.Visible(spanVec);
                        if(vis>380)liveGoal=jumpFrom+spanVec*(380/vis);
                        jumpTo=V.Mix(jumpTo,liveGoal,Ease.Follow(2.2,dt));
                        V dir=jumpTo-jumpFrom;
                        if(dir.Squared>4)jumpYaw=Math.Atan2(dir.x,dir.z);
                    }
                    double s=Ease.Limit((u-.26)/.52);
                    // True ballistic horizontal curve: energetic launch, natural gentle deceleration
                    double flight=1-Math.Pow(1-s,1.32);
                    path.center=V.Mix(jumpFrom,jumpTo,flight);
                }
                else
                {
                    // Soft forward landing carry-through (no brick-wall dead stop)
                    V remVec=point-Pursuit.Forward(jumpYaw)*Pursuit.Radius-path.center;
                    double remVis=Pursuit.Visible(remVec);
                    if(remVis>8)
                    {
                        double decay=1-Ease.Limit((u-.78)/.22);
                        double carry=Math.Min(remVis/Math.Max(.02,dt),190*decay);
                        path.center+=remVec*(carry*dt/Math.Max(.001,remVec.Length));
                    }
                }
                path.yaw+=Ease.Delta(jumpYaw-path.yaw)*Ease.Follow(20,dt);
            }
            if(age>=jumpDuration)
            {
                bool keepRunning=false;
                if(!pouncePreview)
                {
                    double rem=Pursuit.Visible(point-path.center);
                    keepRunning=rem>80;
                    V exitVel=Pursuit.Forward(jumpYaw)*(keepRunning?Math.Min(680,rem*2.2):35);
                    path.LandAt(path.center,jumpYaw,exitVel);
                }
                pouncePreview=false;
                jumpLaunched=false;
                bool preyToy=activeToy==CursorToys.Laser||activeToy==CursorToys.Mouse;
                pounceCooldown=(preyToy?2.4:3.5)+rng.NextDouble()*(preyToy?1.5:2.0);
                peakCursorSpeed=0;
                approachActive=false;
                runApproachTime=0;
                manual="";
                if(keepRunning)
                {
                    gaitMix=.85;
                    Change("run",.10);
                }
                else
                {
                    gaitMix=0;
                    Change("idle",.12);
                }
                pouncing=false;
            }
        }
        if(f.scroll!=0 && !playing && !pouncing && !petting && !startling)
        {
            bool wasRolling=action=="roll";
            if(!wasRolling)Change("roll",.144);
            quietWheel=0;
            scrollEnergy=Math.Min(1,scrollEnergy+Math.Abs(f.scroll)/360.0);
            int nextSign=f.scroll>0?1:-1;
            if(!wasRolling||nextSign!=wheelSign)
            {
                wheelSign=nextSign;
                if(path.screenSpeed<35)path.Pivot(-wheelSign*1.135,260/Pursuit.Radius);
            }
        }
        if(action=="roll")
        {
            quietWheel+=dt;
            scrollEnergy=Math.Max(0,scrollEnergy-dt*2.4);
            double settleWait=f.fastRest?.16:.26;
            double speed=quietWheel>settleWait?3.20:1.22+scrollEnergy*1.45;
            rollSpeed=Ease.Mix(rollSpeed,speed,Ease.Follow(13,dt));
            double next=rollPhase+rollSpeed*dt;
            if(quietWheel>settleWait && Math.Floor(next+.1)>Math.Floor(rollPhase+.1))
            {
                Change("idle",.30);pause=.30;
            }
            rollPhase=next;
        }
        OverlayVoice(f.volume,dt);
        bool willHold=(f.grab||manual=="stretch")&&!playing&&!pouncing&&!petting&&!startling;
        if(playing||pouncing||petting||startling||willHold||action=="roll")
        {
            paw=pending=hit=lastPaw=afterNext=0;
            if(playing)calling=-1;
        }
        else Tap(f.press,dt);
        heldTime=willHold?heldTime+dt:0;
        hold=Ease.Bound(hold+(willHold?dt/.24:-dt/.2),0,1);
        ball=willHold;
        // Start a chase from planted paws. Bringing the hips up takes a few
        // frames; allowing Follow to accelerate through them drags a seated cat.
        bool lowRest=action=="sit"||action=="loading"||action=="idle";
        if(!f.fastRest && manual=="" && visibleGap>=96 && !willHold && lowRest && body.hips.y<23)
        {
            pause=0;
            path.pivoting=false;
            Change("rise",.18);
        }
        bool rising=action=="rise" && age<.18;
        bool waking=action=="wake" && fastWake && age<.29 && !eventNow;
        bool watching=sitWatch||inDeadzone||(!f.fastRest&&petCharge>.08&&visibleGap<96)||
            (restingSleep&&!moved&&!eventNow);
        if(moved||eventNow||(manual!=""&&!idleQuirkPlaying)||calling>=0||playing||pouncing||petting||startling||
            action=="roll"||action=="wake"||rising||ball||f.demo!=null&&f.demo!="")
        {
            if(moved||eventNow||playing||pouncing||petting||startling||action=="roll"||action=="wake"||ball)
            {
                rest=0;standing=false;idleQuirkTried=false;idleQuirkAt=0;
            }
            else if(!idleQuirkPlaying)
            {
                rest=0;standing=false;
            }
        }
        else if(!idleQuirkPlaying&&paw==0&&!(inDeadzone&&path.screenSpeed>15)&&path.Settled(watching))rest+=dt;
        // Subtle natural energy rhythm: sprinting/pouncing tires slightly; resting/petting recovers
        if(action=="run")energy=Math.Max(.25,energy-dt*.055);
        else if(pouncing)energy=Math.Max(.25,energy-dt*.22);
        else if(action=="sleep"||action=="lieDown"||action=="sit"||petting)energy=Math.Min(1,energy+dt*.085);
        else energy=Math.Min(1,energy+dt*.02);
        if(rest>.5&&!standing&&path.Settled(watching)&&!inPetZone&&!sitWatch)
        {
            standing=true;
            double goal=path.RestDirection(0,f.width/f.unit,0,f.height/f.unit/Axes.Below);
            if(Math.Abs(Ease.Delta(path.yaw-goal))>.18)path.Pivot(goal,95/Pursuit.Radius);
        }
        if(action=="spinFall")
        {
            double target=-Math.PI/4;
            if(age>.37&&age<1.48)
                path.yaw+=Ease.Delta(target-path.yaw)*Math.Min(1,dt/Math.Max(dt,1.44-age));
        }
        // Tier 3 (Run-up + optional Pounce): When the cursor is very far away, first sprint
        // to close into striking range, then probabilistically (energy-influenced ~35-65%)
        // pause-crouch and pounce right onto the cursor.
        if(!f.fastRest&&!playing&&!pouncing&&!petting&&!startling&&!willHold&&action!="roll"&&action!="sleep"&&action!="wake"&&
            manual==""&&shakes.Count<2)
        {
            bool preyToy=activeToy==CursorToys.Laser||activeToy==CursorToys.Mouse;
            bool playToy=activeToy==CursorToys.Yarn||activeToy==CursorToys.Feather;
            double pounceGap=preyToy?375:playToy?410:440;
            if(visibleGap>145&&!approachActive&&action!="run")
                path.RestRadius=35+rng.NextDouble()*19;
            if(visibleGap>pounceGap&&!approachActive&&pounceCooldown<=0)
            {
                approachActive=true;
                runApproachTime=0;
                double boost=preyToy?.20:playToy?.10:0;
                approachWillPounce=rng.NextDouble()<Math.Min(.88,.35+.30*energy+boost);
            }
            if(approachActive)
            {
                if(visibleGap<165)
                {
                    approachActive=false;
                    runApproachTime=0;
                }
                else
                {
                    if(action=="run"||path.curb>180)runApproachTime+=dt;
                    // After a genuine running approach (0.22s+), once in sweet-spot leap range
                    // (205..405 units), plant paws, crouch briefly, and leap right onto the cursor!
                    if(approachWillPounce&&pounceCooldown<=0&&runApproachTime>=.22&&
                        visibleGap>=205&&visibleGap<=405)
                    {
                        approachActive=false;
                        runApproachTime=0;
                        StartPounce(point,false);
                        pouncing=true;
                    }
                }
            }
        }
        else
        {
            approachActive=false;
            runApproachTime=0;
        }
        if(f.fastRest)path.RestRadius=Pursuit.Radius;
        V pursuer=point;
        if(willHold)pursuer+=new V(0,0,7.5/Axes.Below);
        bool brake=shakes.Count>=2||action=="purr360";
        if(action=="purr360")pursuer=centerOfPlay;
        else if(brake)pursuer=Plane(shakes.Middle,f.unit);
        releaseTime=Math.Max(0,releaseTime-dt);
        bool holdStill=action=="spinFall"||pouncing||petting||startling||rising||waking||
            (!path.pivoting&&watching&&!eventNow&&paw==0&&calling<0);
        path.Follow(pursuer,brake?new V():path.velocity,dt,holdStill,brake,releaseTime>0);
        if(playing||pouncing||petting||startling||rising||action=="roll"||manual!=""&&manual!="stretch")return;
        if(action=="wake"&&age<(fastWake?.29:2.8)&&manual==""&&!eventNow)return;
        quickRest=f.fastRest;
        double sitAt=quickRest?1.0:restSitAt;
        double lieAt=quickRest?2.2:restLieAt;
        double sleepAt=quickRest?3.71:restSleepAt;
        // Spontaneous pre-sleep feline quirks (wash, knead, gentle curiosity tap, or rare easter eggs)
        // Only occasionally (global 20-30s cooldown, at most once per rest), keeping desktop life fresh!
        if(!quickRest&&action=="sit"&&!idleQuirkTried&&!path.pivoting&&idleQuirkCooldown<=0&&
            paw==0&&calling<0&&busyAge<=0&&!willHold)
        {
            if(idleQuirkAt<=0)idleQuirkAt=4.2+rng.NextDouble()*2.6;
            if(rest>=idleQuirkAt)
            {
                idleQuirkTried=true;
                if(rng.NextDouble()<.65)
                {
                    idleQuirkCooldown=20+rng.NextDouble()*10;
                    double roll=rng.NextDouble();
                    double washCut=energy<.50?.36:.24;
                    if(roll<washCut)
                    {
                        manual="wash";duration=2.45;idleQuirkPlaying=true;
                        Change("wash",.20);age=0;
                        return;
                    }
                    else if(roll<.44)
                    {
                        manual="knead";duration=2.65;idleQuirkPlaying=true;
                        Change("knead",.20);age=0;
                        return;
                    }
                    else if(roll<.64)
                    {
                        // Playful curiosity poke at the idle cursor (left or right paw)
                        Tap(rng.Next(2)==0?1:2,dt);
                    }
                    else if(roll<.82)
                    {
                        // Easter egg 1: authentic hind-leg ear scratch + head shake!
                        manual="earScratch";duration=2.35;idleQuirkPlaying=true;
                        Change("earScratch",.18);age=0;
                        return;
                    }
                    else
                    {
                        // Easter egg 2: spot & bat at an invisible floating butterfly!
                        manual="peekBug";duration=2.75;idleQuirkPlaying=true;
                        Change("peekBug",.18);age=0;
                        return;
                    }
                }
            }
        }
        bool settled=path.Settled(watching);
        if(action=="sit"&&calling>=0&&watching&&settled&&!path.pivoting)
        {
            rest=sitAt;standing=true;return;
        }
        if(busyAge>.22&&path.screenSpeed<25&&settled&&rest>=.10)Change("loading",.31);
        else if(rest>lieAt&&settled)
        {
            if(action=="lieDown"&&age>=1.51&&rest>=sleepAt)Change("sleep",.22);
            else if(action!="sleep")Change("lieDown",.18);
        }
        else if(rest>=sitAt&&settled)Change("sit",.34);
        else if(pause>0)pause-=dt;
        else TrackGait(dt);
    }

    Posture BasePose(double dt)
    {
        switch(action)
        {
            case "walk": return Gait(dt,false);
            case "run": return Gait(dt,true);
            case "sit": return Moves.Sit(age,false);
            case "loading":
                if(manual=="loading"||rest>=1.14)return Moves.Sit(age,true);
                Posture lp=Moves.Idle(age);
                lp.spinner=1;
                return Posture.Mix(lp,Moves.Sit(age,true),Ease.Ramp(rest,.80,1.14));
            case "lieDown":
            {
                double u=Ease.Limit((manual=="lieDown"?0:.2775)+age/2.1);
                Posture p=Moves.Settle(u);
                if(u>=1)
                {
                    // Gentle cozy breathing while lying awake before falling asleep
                    double breath=Math.Sin(age*2.2);
                    p.chest.y+=.45*breath;
                    p.head.y+=.25*breath;
                }
                if(manual!="lieDown")
                {
                    double sleepAt=quickRest?3.71:restSleepAt;
                    p.snooze=quickRest?Ease.Ramp(u,.91,.99):Ease.Ramp(rest,sleepAt-1.0,sleepAt-.1);
                }
                return p;
            }
            case "sleep":
                if(manual!="sleep")return Moves.Sleep(age);
                if(age>=.91)return Moves.Sleep(age-.91);
                Posture nap=Moves.Settle(.28+.72*Ease.Limit(age/.88));
                nap.snooze=Ease.Ramp(age,.74,.91);
                return nap;
            case "wake":
                return Moves.Wake(Ease.Limit(fastWake?age/.88:age/2.8));
            case "roll": return Moves.Roll(rollPhase);
            case "purr360": return Moves.Purr(Ease.Limit(age/2.6));
            case "spinFall": return Moves.Stumble(Ease.Limit(age/3.6));
            case "wash": return Moves.Wash(Ease.Limit(age/2.45));
            case "knead": return Moves.Knead(Ease.Limit(age/2.65));
            case "pounce": return Moves.Pounce(Ease.Limit(age/Math.Max(.1,jumpDuration)),jumpHeight);
            case "earScratch": return Moves.EarScratch(Ease.Limit(age/2.35));
            case "peekBug": return Moves.PeekBug(Ease.Limit(age/2.75));
            case "pet": return Moves.Pet(petPhase,restRight?-petLean:petLean,petWasSitting);
            case "startle": return Moves.Startle(Ease.Limit(age/.58));
            default: return Moves.Idle(age);
        }
    }

    void Enliven(ref Posture p,double dt)
    {
        bool busy=action=="spinFall"||action=="roll"||action=="sleep"||action=="wake";
        // Second-order ear spring driven by acceleration, turns and paw impacts.
        double accel=(path.speed-prevSpeed)/Math.Max(.008,dt);
        prevSpeed=path.speed;
        double impulse=Ease.Bound(accel*.00045,-.28,.28)+(hit!=0?.26:0);
        int steps=Math.Max(1,(int)Math.Ceiling(dt/.012));
        double h=dt/steps;
        for(int i=0;i<steps;i++)
        {
            earVel+=((-earSpring)*260-earVel*16+impulse*42)*h;
            earSpring=Ease.Bound(earSpring+earVel*h,-.35,.35);
            impulse=0;
        }
        // Organic irregular blinking + affectionate slow-blink ("cat I-love-you") when calm
        if(quickRest)
        {
            blink+=dt;
            if(blink>4.4)blink-=4.4;
            if(!busy && p.open>.6 && p.happy<.3 && p.dizzy<.1)
            {
                double dip=Ease.Window(blink,3.82,3.90,3.95,4.06);
                p.open=Math.Min(p.open,1-.95*dip);
            }
        }
        else
        {
            blinkTimer+=dt;
            if(blinkTimer>=nextBlink+blinkDur)
            {
                blinkTimer=0;
                nextBlink=2.1+rng.NextDouble()*4.3;
                double r=rng.NextDouble();
                if((action=="idle"||action=="sit")&&r<.14)
                {
                    blinkKind=2;blinkDur=.72; // Affectionate slow-blink
                }
                else if(r<.28)
                {
                    blinkKind=1;blinkDur=.36; // Playful double-blink
                }
                else
                {
                    blinkKind=0;blinkDur=.18; // Normal blink
                }
            }
            if(!busy && action!="pet" && action!="startle" && p.open>.6 && p.happy<.3 && p.dizzy<.1 && blinkTimer>=nextBlink)
            {
                double bu=Ease.Limit((blinkTimer-nextBlink)/Math.Max(.08,blinkDur));
                double dip=blinkKind==1
                    ? Math.Max(Ease.Pulse(bu,.24,.20),Ease.Pulse(bu,.76,.20))
                    : blinkKind==2
                        ? Ease.Window(bu,0,.35,.62,1)
                        : Ease.Pulse(bu,.45,.45);
                p.open=Math.Min(p.open,1-.95*dip);
                if(blinkKind==2)p.happy=Math.Max(p.happy,.38*dip);
            }
        }
        // Independent organic ear flicks (listening to ambient sounds)
        earTwitchTimer+=dt;
        double twitchL=0,twitchR=0;
        if(earTwitchTimer>=earTwitchNext+.26)
        {
            earTwitchTimer=0;
            earTwitchNext=quickRest?4.5:(3.2+rng.NextDouble()*5.5);
            earTwitchSide=quickRest?1:(rng.Next(2)==0?1:-1);
        }
        if(earTwitchTimer>=earTwitchNext)
        {
            double tu=Ease.Limit((earTwitchTimer-earTwitchNext)/.26);
            double flick=Ease.Pulse(tu,.42,.42);
            if(earTwitchSide>0)twitchL=flick; else twitchR=flick;
        }
        // Dynamic hunter pupil dilation: expands into glossy boba orbs when pouncing/swatting/hunting,
        // subtly relaxes into vertical almond when peacefully sitting or drowsy.
        // Toy synergy: Laser/Mouse triggers peak hunter alertness; Fish triggers bright foodie sparkle;
        // Yarn/Feather triggers playful wide-eyed curiosity.
        bool preyToy=activeToy==CursorToys.Laser||activeToy==CursorToys.Mouse;
        bool fishToy=activeToy==CursorToys.Fish;
        bool playToy=activeToy==CursorToys.Yarn||activeToy==CursorToys.Feather;
        double pace=Ease.Ramp(path.screenSpeed,15,240);
        double excited=Ease.Limit(pace*.45+(paw!=0?.85:0)+(calling>=0?.7:0)+(hold>0?.75:0)+
            (action=="purr360"?.95:0)+(action=="knead"?.78:0)+(action=="wash"?.62:0)+
            (action=="pounce"?1:0)+(action=="peekBug"?.95:0)+(action=="startle"?1:0)+
            (preyToy?.26:playToy?.16:fishToy?.22:0));
        double wantPupil=(action=="pounce"||action=="startle"||action=="peekBug"||paw!=0)?.95
            :(action=="run"||hold>0)?.65
            :(action=="sit"&&rest>3.5||action=="lieDown")?(preyToy?0:-.35)
            :(pace*.55-.12+(preyToy?.36:playToy?.22:fishToy?.18:0));
        wantPupil=Ease.Bound(wantPupil,-.45,1.0);
        pupilSmooth=Ease.Mix(pupilSmooth,wantPupil,Ease.Follow(wantPupil>pupilSmooth?11:4.2,dt));
        if(p.pupil==0)p.pupil=pupilSmooth;
        else p.pupil=Math.Max(p.pupil,pupilSmooth);

        if(!busy&&action!="pet")
        {
            double sway=Math.Sin(step*2.1);
            double turnEar=Ease.Bound(path.turnRate*.022,-.12,.12);
            double toyEar=preyToy?.07:playToy?.04:0;
            p.earL+=.04*Math.Sin(step*3.4)+.14*twitchL+earSpring+turnEar;
            p.earR+=.04*Math.Sin(step*3.4+.9)+.14*twitchR+earSpring-turnEar;
            p.spreadL+=.09*twitchL+.05*excited+Math.Abs(earSpring)*.45+toyEar;
            p.spreadR+=.09*twitchR+.05*excited+Math.Abs(earSpring)*.45+toyEar;
            if(action=="idle"||action=="sit")
            {
                double tilt=Ease.Bound(look*.28,-.20,.20)+.05*sway;
                p.look.z+=tilt;
            }
            p.tiltTip+=.26*Math.Sin(step*3.1)+.35*excited*Math.Sin(step*5.8)+(fishToy?.22*Math.Sin(step*4.6):0);
            p.spark=Ease.Limit(p.spark+excited*.85+.25*Ease.Ramp(path.speed,12,180)+(fishToy?.24:0));
            p.smile=Ease.Limit(p.smile+.45+.45*excited+(action=="sit"?.28:0)+(fishToy?.22:0));
            p.blush=Ease.Limit(p.blush+.20+.62*excited+(p.happy>.4?.35:0)+(fishToy?.18:0));
        }
        else if(action=="sleep")
        {
            p.blush=Math.Max(p.blush,.34);
            p.smile=Math.Max(p.smile,.38);
            if(sleepPeek>.02)
            {
                double pk=Math.Sin(Math.PI*sleepPeek);
                p.open=Math.Max(p.open,.28*pk);
                p.earL+=.22*pk;
                p.spreadL+=.18*pk;
            }
        }
    }

    public void Step(FrameInput f)
    {
        double dt=Ease.Bound(f.dt,.001,.06);
        double unit=f.unit>0?f.unit:1;
        V pixels=new V(f.x,0,f.y);
        V point=Plane(pixels,unit);
        if(!initialized||f.reset)
        {
            Reset(point,pixels,f.time);
            dt=.016;
        }
        step+=dt;
        activeToy=(!f.fastRest&&f.toyReaction)?f.toy:CursorToys.Default;
        path.Observe(point,f.time);
        PrepareDemo(ref f);
        Direct(ref f,pixels,point,dt);
        age+=dt;
        if(path.screenSpeed<12)stillTime+=dt; else stillTime=0;

        Posture target=BasePose(dt);
        if(restRight&&OrientedRest(action))target=target.Mirror();
        double t=blend>0?Ease.Smooth(age/blend):1;
        // Fold in from the base of the tail after the head has tucked.
        // Uncurl it last on landing, with the feet already taking weight.
        double tailBlend=action=="roll"?Ease.Ramp(age,.045,.219):
            pause>0&&action=="idle"?Ease.Ramp(age,.008,.30):t;
        body=t<1||tailBlend<1?Posture.Mix(previous,target,t,tailBlend):target;
        if(t<1 && previous.groom!=0)
        {
            // An interrupted wipe must travel around the cheek. A straight
            // crossfade from the ear to a planted pose cuts through the face.
            int arm=previous.groom>0?0:1;
            double arc=4*t*(1-t)*Math.Abs(previous.groom)*(1-Math.Abs(target.groom));
            body.Put(arm,body.Foot(arm)+new V(arm==0?7:-7,0,10)*arc);
        }
        if(action=="idle"&&pause>0)
        {
            double spring=Ease.Pulse(age,.198,.098);
            body.head.y-=spring*3;
            body.chest.y-=spring*1.8;
            body.earL+=.23*spring;body.earR+=.18*spring;
            body.head.y+=1.45*Ease.Pulse(age,.267,.064);
        }
        if(action=="wake"&&fastWake)
        {
            // A short startle out of a nap. Open the eyes before the leap,
            // draw the paws underneath, and extend them before touchdown.
            double u=Ease.Limit(age/.29);
            double hop=Math.Sin(Math.PI*u);
            body=Posture.Mix(previous,Moves.Idle(0),Ease.Ramp(u,.04,.96),Ease.Ramp(u,.15,1));
            body.snooze=0;
            body.open=Ease.Mix(previous.open,1,Ease.Ramp(u,0,.31));
            body.offset.y+=9*hop;
            body.head.y+=5*Ease.Pulse(u,.26,.26);
            body.fl.y+=5.5*hop;body.fr.y+=4*hop;
            body.earL+=.24*hop;body.earR+=.18*hop;
            body.spark=hop;
        }
        if(action=="sit"&&t<1)
        {
            // Ease the hips into the cushion, then let the head settle.
            double weight=Ease.Pulse(t,.70,.30);
            body.hips.y-=1.6*weight;
            body.chest.y-=1.15*weight;
            body.head.y-=1.35*Ease.Pulse(t,.81,.19);
        }

        Posture p=body;
        if(action=="wake")p.snooze*=Ease.Ramp(age,.10,0);
        if(paw!=0&&previous.snooze>.3&&age<.25)
        {
            p.open=Math.Max(p.open,Ease.Ramp(age,0,.076));
            p.snooze*=Ease.Ramp(age,.06,0);
        }
        bool clipped=action=="roll"||action=="purr360"||action=="spinFall"||action=="pounce"||
            action=="sleep"||action=="lieDown"||action=="wake"||action=="wash"||action=="knead"||
            action=="earScratch"||action=="peekBug"||action=="pet"||action=="startle";
        double swayWeight=clipped?0:(action=="sit"||action=="loading")?.18:1;
        path.Sway(ref p,dt,swayWeight);

        double aimWeight=clipped||action=="loading"?0:action=="sit"?.85:1;
        if(paw!=0)aimWeight=Math.Max(aimWeight,1);
        Aim(ref p,dt,aimWeight);

        if(paw!=0)
            Strike(ref p,point,Ease.Ramp(path.speed,25,160));
        if(calling>=0)
            Moves.Call(ref p,calling,volume);
        if(hold>0)
            Moves.Carry(ref p,heldTime,Ease.Smooth(hold));

        Enliven(ref p,dt);

        bool stationary=action=="idle"||action=="sit"||action=="loading"||action=="pet";
        bool lifted=nextDemo!=""||action=="knead"||action=="roll"||action=="purr360"||action=="spinFall"||action=="pounce"||
            action=="sleep"||action=="lieDown"||action=="wake"||action=="wash"||
            action=="earScratch"||action=="peekBug"||action=="startle";
        feet.Plant(ref p,path,dt,paw,stationary,lifted,hold);
        if(paw==1||paw==2)
        {
            // A second hit can start while the supporting paw is still
            // returning from a previous stroke. Let it bear weight first.
            int support=2-paw;
            V foot=p.Foot(support);
            foot.y*=1-.58*Ease.Window(swatTime,.16,.36,.53,.74)*(1-Ease.Ramp(path.speed,35,120));
            p.Put(support,foot);
        }

        p.yaw+=path.yaw;
        pose=p;

        if(action=="spinFall"||action=="purr360"||action=="roll"||action=="pounce"||action=="pet"||action=="startle")state=action;
        else if(ball)state="stretch";
        else if(paw!=0)state=paw==1?"pawLeft":paw==2?"pawRight":"pawBoth";
        else if(calling>=0)state="meow";
        else state=action;

        x=path.center.x*unit;
        y=path.center.z*unit*Axes.Below;
    }
}

