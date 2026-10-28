using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Network
{
    /// <summary>Project modelling values in metres, not a jurisdiction's engineering standard.</summary>
    public sealed class RoadPhysicalProfile : IEquatable<RoadPhysicalProfile>
    {
        public static readonly RoadPhysicalProfile Default=new RoadPhysicalProfile();
        public const double MaximumDeckThickness=5,MaximumRequiredClearance=20;
        public double DeckThickness { get; }
        public double RequiredClearance { get; }
        public RoadPhysicalProfile(double deckThickness=0.45,double requiredClearance=4.5)
        {
            if(Measurements.Finite(deckThickness,"deckThickness")<0.05||deckThickness>MaximumDeckThickness||Measurements.Finite(requiredClearance,"requiredClearance")<0.5||requiredClearance>MaximumRequiredClearance)throw new ArgumentException("Pomost: grubość pionowa 0,05–5 m; wymagana wolna wysokość nad drogą 0,5–20 m.");
            DeckThickness=deckThickness;RequiredClearance=requiredClearance;
        }
        public RoadPhysicalProfile With(double? thickness=null,double? clearance=null)=>new RoadPhysicalProfile(thickness??DeckThickness,clearance??RequiredClearance);
        public bool Equals(RoadPhysicalProfile other)=>other!=null&&DeckThickness==other.DeckThickness&&RequiredClearance==other.RequiredClearance;
        public override bool Equals(object obj)=>obj is RoadPhysicalProfile other&&Equals(other);
        public override int GetHashCode()=>HashCode.Combine(DeckThickness,RequiredClearance);
        public static RoadPhysicalProfile Envelope(IEnumerable<RoadPhysicalProfile> values)
        {var list=values.ToArray();return list.Length==0?Default:new RoadPhysicalProfile(list.Max(p=>p.DeckThickness),list.Max(p=>p.RequiredClearance));}
    }
}
