using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public interface IGroundSurface
    {
        double HeightAt(double x,double z);
    }
    public sealed class FlatGroundSurface : IGroundSurface
    {
        public static readonly FlatGroundSurface Default=new FlatGroundSurface();
        public double Height { get; }
        public FlatGroundSurface(double height=0)=>Height=Measurements.Finite(height,nameof(height));
        public double HeightAt(double x,double z)=>Height;
    }
}
