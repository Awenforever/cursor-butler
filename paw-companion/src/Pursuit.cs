using System;

// Filtering and steering happen on the ground plane, in model-space units.
// In the short direction of the plane a step projects to a much smaller
// screen distance. Use projected speed for decisions, actual stride for feet.
internal sealed class Pursuit
{
    public const double Radius=41.8;
    public double RestRadius=Radius;
    public V center,cursor,velocity,travel;
    public double yaw,turnRate,speed,screenSpeed,curb;
    public bool pivoting;
    double target,rotationGoal,turnSpeed,reverse,swerve,spinSign;
    V previous,lag,drag,chaseVel;
    double spring,torque,brakeDip,prevTravelSpeed;
    readonly V[] recent=new V[24];
    readonly double[] times=new double[24];
    int count,index;

    public static V Forward(double angle){return new V(Math.Sin(angle),0,Math.Cos(angle));}
    public static V Right(double angle){return new V(Math.Cos(angle),0,-Math.Sin(angle));}
    public static double Visible(V v)
    {
        return Math.Sqrt(v.x*v.x+v.z*v.z*Axes.Below*Axes.Below);
    }
    // A quiet pointer can still be an entire screen ahead of us. Check the
    // ground-plane range (including depth) and the kitten's actual last step.
    // A near hover may deliberately hold the kitten off the pursuit radius.
    public bool Settled(bool watching)
    {
        double range=RestRadius+2;
        return !pivoting && speed<9 && travel.Squared<36 && Math.Abs(turnRate)<.25 &&
            (watching || (cursor-center).Squared<=range*range);
    }
    public void Reset(V point)
    {
        index=count=0; yaw=target=-Math.PI/4;
        RestRadius=Radius;
        center=point-Forward(yaw)*Radius;
        cursor=previous=point;
        turnRate=speed=screenSpeed=curb=reverse=swerve=spinSign=spring=torque=brakeDip=prevTravelSpeed=0;
        velocity=travel=lag=drag=inertia=chaseVel=new V();pivoting=backing=false;
    }
    public void Pivot(double to,double rate)
    {
        pivoting=true;rotationGoal=to;turnSpeed=rate;
    }
    public double RestDirection(double left,double right,double top,double bottom)
    {
        V curGoal=cursor-Forward(yaw)*Radius;
        double curMargin=Math.Min(curGoal.x-left,right-curGoal.x);
        double curVertical=Math.Min((curGoal.z-top)*Axes.Below-62,(bottom-curGoal.z)*Axes.Below);
        // Keep a good three-quarter view. A cat settling with its back to us
        // takes a few more steps around the pointer before sitting down.
        if(curMargin>=20 && curVertical>=0 && Math.Cos(yaw)>=.47)
            return yaw;
        double prefer=yaw>=0?.88:-.88;
        double best=yaw,score=double.PositiveInfinity;
        for(int i=-20;i<=20;i++)
        {
            double a=Math.PI*i*.05;
            V goal=cursor-Forward(a)*Radius;
            double margin=Math.Min(goal.x-left,right-goal.x);
            double vertical=Math.Min((goal.z-top)*Axes.Below-62,(bottom-goal.z)*Axes.Below);
            double backPenalty=5*Math.Max(0,.47-Math.Cos(a));
            double cost=Math.Abs(Ease.Delta(a-yaw))+1.2*Math.Abs(Ease.Delta(a-prefer))+backPenalty;
            cost+=.06*Math.Max(0,20-margin)+(vertical<0?50:0);
            if(cost<score){score=cost;best=a;}
        }
        return best;
    }
    public void Observe(V pointer,double time)
    {
        // Include stationary samples. Otherwise the first movement after a
        // pause looks like zero velocity for a whole frame.
        if(count==0 || time>times[index])
        {
            index=(index+1)%recent.Length;
            times[index]=time;recent[index]=pointer;
            count=Math.Min(count+1,recent.Length);
        }
        cursor=pointer;velocity=new V();
        if(count>1)
        {
            int a=index;
            double start=time-.05;
            for(int n=1;n<count && times[a]>start;n++)a=(a+recent.Length-1)%recent.Length;
            V anchor=recent[a];
            if(times[a]<start && a!=index)
            {
                int b=(a+1)%recent.Length;
                double period=times[b]-times[a];
                anchor=period>.12?recent[b]:V.Mix(anchor,recent[b],(start-times[a])/Math.Max(.001,period));
            }
            velocity=(cursor-anchor)*20;
        }
        screenSpeed=Visible(velocity);
    }

    public V ChaseVelocity { get { return chaseVel; } }
    public void LandAt(V position,double facing,V carryVel)
    {
        center=position;
        yaw=target=facing;
        turnRate=0;
        chaseVel=carryVel;
        speed=carryVel.Length;
        V normal=Forward(yaw);
        curb=speed*Math.Sqrt(normal.x*normal.x+.72*.72*normal.z*normal.z);
        pivoting=backing=false;
    }
    bool backing;
    public void Follow(V goal,V lead,double dt,bool freeze,bool brake,bool fastReturn)
    {
        V origin=center;
        if(!freeze)
        {
            int steps=Math.Max(1,(int)Math.Ceiling(dt/.006));
            double h=dt/steps;
            for(int n=1;n<=steps;n++)
            {
                V point=V.Mix(previous,goal,(double)n/steps);
                V ray=point-center;
                double distance=ray.Length;
                double pace=Visible(lead);
                if(reverse>7&&pace>110&&!brake&&!pivoting)backing=true;
                if(pace<70||brake||ray.Dot(lead)>.3*Radius*lead.Length)backing=false;
                V anticipation=lead*(.045+.060*Ease.Ramp(pace,150,420));
                if(anticipation.Squared>Radius*Radius*2.56)
                    anticipation=anticipation.Unit(V.Z)*(1.6*Radius);
                V aim=ray+anticipation;
                if(pivoting)
                {
                    double gap=Ease.Delta(rotationGoal-target);
                    target+=Ease.Bound(gap,-turnSpeed*h,turnSpeed*h);
                }
                else if(backing)
                    target=Math.Atan2(lead.x,lead.z);
                else if(!brake&&aim.Length>Radius*(.45-.25*Ease.Ramp(pace,150,420)))
                    target=Math.Atan2(aim.x,aim.z);

                // Damped heading with a stable choice of side through a U-turn.
                double sprint=Ease.Ramp(pace,280,850);
                double angle=Ease.Delta(target-yaw);
                if(Math.Abs(angle)>2.6&&spinSign==0)spinSign=Math.Sin(yaw)>0?-1:1;
                if(Math.Abs(angle)>2.4&&spinSign!=0&&Math.Sign(angle)!=spinSign)
                    angle+=Ease.Tau*spinSign;
                else spinSign=Math.Abs(angle)>.6?Math.Sign(angle):0;
                double kTurn=Ease.Mix(441,540,sprint), dTurn=Ease.Mix(42,46,sprint), maxTurn=Ease.Mix(17,22,sprint);
                turnRate=Ease.Bound(turnRate+h*(kTurn*angle-dTurn*turnRate),-maxTurn,maxTurn);
                yaw=Ease.Delta(yaw+h*turnRate);
                double rad=RestRadius;
                V front=Forward(yaw);
                if(pivoting)
                {
                    V step=ray-front*rad;
                    center+=step*Math.Min(1,700*h/Math.Max(.0001,step.Length));
                    chaseVel=new V();
                    continue;
                }

                // Multi-tier autonomous physical chasing:
                //   - Close & normal-pace zone: unhurried-to-brisk walking (up to ~245) without prematurely galloping
                //   - Far or fast-moving zone: smooth acceleration into trot -> full gallop (up to ~1060)
                //   - Smooth deceleration back through trot -> walk -> idle as kitten nears cursor
                if(distance>rad)
                {
                    double outside=distance-rad;
                    double far=Ease.Ramp(outside,94,265);
                    double brisk=Ease.Ramp(pace,185,475)*Ease.Ramp(outside,22,95);
                    double runBlend=fastReturn?1:Math.Max(far,brisk);
                    // Match the cursor's forward velocity and close the
                    // residual gap. A still target should never be overshot.
                    double alongRay=Ease.Bound(lead.Dot(ray)/distance,0,700);
                    double walkCap=Math.Min(260,alongRay+outside*9);
                    double runCap=fastReturn?960:Ease.Mix(340,980,Ease.Ramp(outside,90,400));
                    double desiredSpeed=Ease.Mix(walkCap,runCap,runBlend);
                    if(runBlend>.12)desiredSpeed=Math.Min(1060,desiredSpeed+pace*.16*runBlend);
                    V desiredVel=ray*(desiredSpeed/Math.Max(.0001,distance));
                    double accelRate=fastReturn?30:Ease.Mix(16,22,runBlend);
                    chaseVel=V.Mix(chaseVel,desiredVel,Ease.Follow(accelRate,h));
                    double closing=chaseVel.Dot(ray)/distance;
                    double limit=outside*15+alongRay;
                    if(closing>limit)chaseVel-=ray*((closing-limit)/distance);
                    center+=chaseVel*h;
                    ray=point-center;distance=ray.Length;
                }
                else
                {
                    chaseVel=V.Mix(chaseVel,new V(),Ease.Follow(26,h));
                    center+=chaseVel*(h*Ease.Ramp(pace,20,110));
                    ray=point-center;distance=ray.Length;
                }

                // When the cursor reverses over a shoulder, step sideways and
                // turn. Pushing the whole body backwards looks like skating.
                double alignment=distance<.45*rad?1:Ease.Ramp(ray.Dot(front)/Math.Max(.001,distance),-.1,.7);
                V error=ray-front*rad;
                double along=lead.Dot(front);
                double walkBack=Ease.Ramp(pace,4,13)*Ease.Ramp(pace,125,95);
                if(error.Squared>.000001 && distance<=rad+12)
                {
                    double rest=210*alignment*(1-.90*Ease.Ramp(pace,260,700))*(backing?.15:1)*Ease.Ramp(distance,rad+12,rad);
                    double limit=rest*h/Math.Max(.0001,Visible(error));
                    double weight=1-.85*walkBack*Ease.Ramp(-along,4,25);
                    center+=error*(weight*Math.Min(Ease.Follow(1/.06,h),limit));
                }
                if(along<-4 && distance<=rad+14)
                {
                    reverse=Math.Min(60,reverse-along*h*Visible(front));
                    V right=Right(yaw);
                    double side=lead.Dot(right);
                    if(reverse<10 && Math.Abs(side)>.3*lead.Length)swerve=Math.Sign(side);
                    else if(swerve==0)swerve=front.x>0?1:-1;
                    center+=right*(swerve*h*Math.Min(430,-5.5*along*walkBack));
                }
                else
                {
                    reverse=Math.Max(0,reverse-h*(40+Math.Max(0,along)));
                    if(reverse==0)swerve=0;
                }
            }
        }
        else
        {
            turnRate*=Math.Exp(-dt*20);
            chaseVel=new V();
        }
        if(pivoting && Math.Abs(Ease.Delta(yaw-rotationGoal))<.03)
        {
            pivoting=false;
            target=yaw;
        }
        previous=goal;
        travel=(center-origin)/Math.Max(.001,dt);
        V tangent=Right(yaw),normal=Forward(yaw);
        double v=travel.Dot(normal),sideway=.45*travel.Dot(tangent);
        speed=Ease.Mix(speed,Math.Sqrt(v*v+sideway*sideway),Ease.Follow(1/.045,dt));
        curb=speed*Math.Sqrt(normal.x*normal.x+.72*.72*normal.z*normal.z);
    }

    public void Sway(ref Posture pose,double dt,double influence)
    {
        // Secondary motion rides on acceleration, head-first turn wave, brake dip,
        // and the tail dragging as a counterbalance rudder behind the shoulders.
        int n=Math.Max(2,(int)Math.Ceiling(dt/.010));
        double h=dt/n;
        for(int i=0;i<n;i++)
        {
            lag=V.Mix(lag,travel,Ease.Follow(1/.03,h));
            inertia+=((lag-drag)*300-inertia*17)*h;drag+=inertia*h;
            torque+=((turnRate*.075-spring)*210-torque*18)*h;
            spring+=torque*h;
        }
        double curSpd=travel.Length;
        double decel=(prevTravelSpeed-curSpd)/Math.Max(.01,dt);
        prevTravelSpeed=curSpd;
        double wantBrake=(decel>260&&curSpd>85)?Ease.Ramp(decel,260,900)*Ease.Ramp(curSpd,85,340):0;
        brakeDip=Ease.Mix(brakeDip,wantBrake,Ease.Follow(wantBrake>brakeDip?14:6.5,dt));

        V recoil=drag-lag;
        double lean=Ease.Bound(recoil.Dot(Forward(yaw))*.02,-6,6)*influence;
        double bank=Ease.Bound(recoil.Dot(Right(yaw))*.016,-4,4)*influence;
        // Wave-turn propagation: head leads into the turn, chest follows, hips trail, tail counterbalances.
        double headingGap=Ease.Delta(target-yaw);
        double turnLead=Ease.Bound(headingGap*.48+turnRate*.040,-.58,.58)*influence*Ease.Ramp(Math.Abs(turnRate)+Math.Abs(headingGap)*2,.25,1.8);
        pose.hips+=new V(.3*bank-1.2*turnLead,-1.8*brakeDip*influence,.4*lean);
        pose.chest+=new V(.6*bank+1.8*turnLead,-.15*Math.Abs(lean)-3.8*brakeDip*influence,.8*lean);
        pose.head+=new V(1.1*bank+3.6*turnLead,-.3*Math.Abs(lean)-1.5*brakeDip*influence,1.35*lean+2.0*brakeDip*influence);
        pose.hipTilt+=.09*turnLead;
        pose.chestTilt-=.13*turnLead;
        pose.look+=new V(turnLead,.022*lean+.06*brakeDip*influence,-.02*bank-.14*turnLead);
        pose.earL+=.02*Math.Max(0,-lean)+.22*brakeDip*influence;
        pose.earR+=.02*Math.Max(0,-lean)+.22*brakeDip*influence;
        if(brakeDip>.02&&influence>.5)
        {
            double brace=4.2*brakeDip*influence;
            pose.fl.z+=brace;pose.fr.z+=brace;
        }
        double w=Ease.Bound(spring,-.75,.75)*influence;
        pose.tailSide-=.95*w;pose.hook-=1.75*w;
        pose.bend+=Ease.Bound(.05*lean,-.3,.3);
    }
    V inertia;
}
