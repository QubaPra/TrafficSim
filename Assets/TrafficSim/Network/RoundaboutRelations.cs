using System;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class RoundaboutLaneChange
    {
        public EntityId Id { get; }
        public EntityId Road { get; }
        public EntityId From { get; }
        public EntityId To { get; }
        public bool Enabled { get; }
        public double Start { get; }
        public double End { get; }
        public RoundaboutLaneChange(EntityId id,EntityId road,EntityId from,EntityId to,bool enabled=true,double start=0.1,double end=0.9)
        {
            if(id.IsEmpty||road.IsEmpty||from.IsEmpty||to.IsEmpty||from==to||Measurements.Finite(start,"start")<0||Measurements.Finite(end,"end")>1||end-start<0.05)throw new ArgumentException("Niepoprawne okno zmiany pasa na obwiedni.");
            Id=id;Road=road;From=from;To=to;Enabled=enabled;Start=start;End=end;
        }
        public RoundaboutLaneChange With(bool? enabled=null,double? start=null,double? end=null)=>new RoundaboutLaneChange(Id,Road,From,To,enabled??Enabled,start??Start,end??End);
        public bool Available(double length)=>(End-Start)*length>=12;
    }
    public sealed class RoundaboutBypass
    {
        public EntityId Id { get; }
        public EntityId FromApproach { get; }
        public EntityId ToApproach { get; }
        public RoundaboutBypass(EntityId id,EntityId from,EntityId to)
        {if(id.IsEmpty||from.IsEmpty||to.IsEmpty||from==to)throw new ArgumentException("Niepoprawny prawoskręt omijający rondo.");Id=id;FromApproach=from;ToApproach=to;}
    }
}
