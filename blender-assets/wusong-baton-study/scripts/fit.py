from pathlib import Path
p=Path(__file__).with_name('make.py')
s=p.read_text().replace("if y>.147 and 1.35<z<1.51 and abs(x)<.19:","if y>.105 and 1.31<z<1.54 and abs(x)<.212:").replace("min(1,(y-.147)/.035,(1.51-z)/.035,(z-1.35)/.04)","min(1,(y-.105)/.036,(1.54-z)/.045,(z-1.31)/.04,abs(x)/.062)").replace(".024*w",".054*w").replace(".012*w",".029*w").replace(".46+.022*breath",".35+.022*breath")
s=s.replace("            foot=bone",'''            if walk:
                # Two-link sagittal solver, linear stance travel and smooth toe clearance.
                hip=bone(p+'UpLeg')
                knee=bone(p+'Leg')
                L,M=hip.length,knee.length
                f=(u%(2*pi))/pi
                travel=(2*f-1) if f<=1 else cos((f-1)*pi)
                ankle=Vector((s*.145,-.004+.215*travel,-.731+.074*lift))
                ray=ankle-hip.head
                alpha=math.acos(min(1,(L*L+ray.length_squared-M*M)/(2*L*ray.length)))
                forward=ray.normalized()
                perp=Vector((0,-1,0));perp=(perp-forward*forward.dot(perp)).normalized()
                aim(p+'UpLeg',forward*cos(alpha)+perp*sin(alpha))
                aim(p+'Leg',ankle-knee.head)
            foot=bone''').replace("-.023-.018*cos(2*t)","-.026-.014*cos(2*t)")
p.write_text(s)
