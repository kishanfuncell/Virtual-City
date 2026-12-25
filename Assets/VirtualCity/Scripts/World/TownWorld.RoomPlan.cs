using UnityEngine;

namespace VirtualCity
{
    // Written by Tools/Township/rooms.py. Unity axes, metres, from the middle of the entrance door.
    public sealed partial class TownWorld
    {
        static readonly Bounds[][] RoomSolids={
            // Knox Club: walls, then furniture
            new Bounds[]{
                new(new(-5.15f,1.8f,4.5f),new(0.3f,3.6f,9.6f)),
                new(new(5.15f,1.8f,4.5f),new(0.3f,3.6f,9.6f)),
                new(new(0f,1.8f,9.15f),new(10.6f,3.6f,0.3f)),
                new(new(0f,1.8f,-0.15f),new(10.6f,3.6f,0.3f)),
                new(new(0f,1.1f,7.7f),new(6.6f,2.2f,2.6f)),
                new(new(-2.925f,0.55f,3.5f),new(1.45f,1.1f,4.2f)),
                new(new(-4.55f,0.8f,8.5f),new(0.8f,1.6f,1f)),
                new(new(4.55f,0.8f,8.5f),new(0.8f,1.6f,1f)),
                new(new(-4.7f,1.2f,3.5f),new(0.6f,2.4f,4f)),
                new(new(4f,0.5f,3.15f),new(2f,1f,5.1f)),
                new(new(-2.05f,0.6f,0.475f),new(0.7f,1.2f,0.75f)),
                new(new(2.05f,0.6f,0.475f),new(0.7f,1.2f,0.75f))
            },
            // Corner Market: walls, then furniture
            new Bounds[]{
                new(new(-5.15f,1.75f,4.5f),new(0.3f,3.5f,9.6f)),
                new(new(5.15f,1.75f,4.5f),new(0.3f,3.5f,9.6f)),
                new(new(0f,1.75f,9.15f),new(10.6f,3.5f,0.3f)),
                new(new(0f,1.75f,-0.15f),new(10.6f,3.5f,0.3f)),
                new(new(0f,0.65f,6.9f),new(4.7f,1.3f,0.8f)),
                new(new(0f,1.3f,8.75f),new(5.6f,2.6f,0.5f)),
                new(new(3.75f,1.05f,8.6f),new(1.1f,2.1f,0.8f)),
                new(new(-2.285f,0.6f,5f),new(1.33f,1.2f,2.1f)),
                new(new(2.285f,0.6f,5f),new(1.33f,1.2f,2.1f)),
                new(new(-4.75f,1.2f,3.4f),new(0.5f,2.4f,4.2f)),
                new(new(-3.9f,0.45f,8.15f),new(1.6f,0.9f,1.7f)),
                new(new(-3.275f,0.55f,0.5f),new(3.05f,1.1f,0.8f)),
                new(new(3.275f,0.55f,0.5f),new(3.05f,1.1f,0.8f))
            },
            // Mercer Hall: walls, then furniture
            new Bounds[]{
                new(new(-5.15f,2.2f,4.5f),new(0.3f,4.4f,9.6f)),
                new(new(5.15f,2.2f,4.5f),new(0.3f,4.4f,9.6f)),
                new(new(0f,2.2f,9.15f),new(10.6f,4.4f,0.3f)),
                new(new(0f,2.2f,-0.15f),new(10.6f,4.4f,0.3f)),
                new(new(0f,1.8f,7.8f),new(7.7f,3.6f,2.4f)),
                new(new(-3.05f,0.475f,3.4f),new(3f,0.95f,3.7f)),
                new(new(3.05f,0.475f,3.4f),new(3f,0.95f,3.7f)),
                new(new(4.3f,1.3f,0.8f),new(1.4f,2.6f,1.6f)),
                new(new(-3.275f,0.45f,0.45f),new(3.05f,0.9f,0.7f)),
                new(new(2.05f,0.45f,0.45f),new(0.6f,0.9f,0.7f))
            },
            // Motor Works: walls, then furniture
            new Bounds[]{
                new(new(-5.15f,1.8f,4.5f),new(0.3f,3.6f,9.6f)),
                new(new(5.15f,1.8f,4.5f),new(0.3f,3.6f,9.6f)),
                new(new(0f,1.8f,9.15f),new(10.6f,3.6f,0.3f)),
                new(new(0f,1.8f,-0.15f),new(10.6f,3.6f,0.3f)),
                new(new(0f,0.65f,8.575f),new(4.9f,1.3f,0.85f)),
                new(new(-1.875f,0.55f,7.575f),new(1.05f,1.1f,0.75f)),
                new(new(1.65f,0.65f,6.95f),new(1.1f,1.3f,1.2f)),
                new(new(3.6f,0.5f,8.15f),new(1.8f,1f,1.7f)),
                new(new(-3.55f,0.475f,8.25f),new(1.5f,0.95f,1.5f)),
                new(new(3.35f,1.4f,3.35f),new(3.3f,2.8f,4.9f)),
                new(new(-2.05f,0.6f,0.5f),new(0.7f,1.2f,0.8f)),
                new(new(-4.6f,0.55f,6.6f),new(0.8f,1.1f,1.2f)),
                new(new(4.7f,1.05f,6.75f),new(0.6f,2.1f,1.9f)),
                new(new(-4.375f,0.45f,1.15f),new(0.85f,0.9f,1.3f))
            },
            // Blue Room: walls, then furniture
            new Bounds[]{
                new(new(-5.15f,1.8f,4.5f),new(0.3f,3.6f,9.6f)),
                new(new(5.15f,1.8f,4.5f),new(0.3f,3.6f,9.6f)),
                new(new(0f,1.8f,9.15f),new(10.6f,3.6f,0.3f)),
                new(new(0f,1.8f,-0.15f),new(10.6f,3.6f,0.3f)),
                new(new(-1.7f,0.65f,7.75f),new(2.6f,1.3f,2.5f)),
                new(new(1.68f,0.9f,7.95f),new(2.92f,1.8f,2.1f)),
                new(new(-3.425f,0.5f,4.55f),new(3.15f,1f,2.7f)),
                new(new(3.425f,0.5f,4.55f),new(3.15f,1f,2.7f)),
                new(new(-3.54f,0.5f,1.75f),new(2.92f,1f,2.1f)),
                new(new(3.54f,0.5f,1.75f),new(2.92f,1f,2.1f)),
                new(new(-4.55f,0.7f,7.45f),new(0.9f,1.4f,2.9f)),
                new(new(4.5f,0.75f,7.45f),new(1f,1.5f,2.7f)),
                new(new(-2.05f,0.45f,0.395f),new(0.7f,0.9f,0.59f)),
                new(new(2.05f,0.45f,0.395f),new(0.7f,0.9f,0.59f))
            },
            // Print Works: walls, then furniture
            new Bounds[]{
                new(new(-5.15f,1.8f,4.5f),new(0.3f,3.6f,9.6f)),
                new(new(5.15f,1.8f,4.5f),new(0.3f,3.6f,9.6f)),
                new(new(0f,1.8f,9.15f),new(10.6f,3.6f,0.3f)),
                new(new(0f,1.8f,-0.15f),new(10.6f,3.6f,0.3f)),
                new(new(0f,0.6f,8.6f),new(5.8f,1.2f,0.8f)),
                new(new(1.925f,0.8f,7.05f),new(1.55f,1.6f,1.5f)),
                new(new(-1.95f,0.65f,7f),new(1.6f,1.3f,0.8f)),
                new(new(-4.35f,0.9f,2.6f),new(1.3f,1.8f,3.2f)),
                new(new(4.6f,0.7f,2.65f),new(0.8f,1.4f,3.5f)),
                new(new(4f,0.5f,8.25f),new(1.6f,1f,1.1f)),
                new(new(2.46f,0.55f,4.225f),new(1.48f,1.1f,2.05f)),
                new(new(-2.75f,0.4f,4.7f),new(1.3f,0.8f,1.1f)),
                new(new(-2.925f,0.4f,0.55f),new(2.35f,0.8f,0.7f)),
                new(new(2.075f,0.5f,0.5f),new(0.65f,1f,0.7f))
            },
        };
        static readonly float[] RoomHeight={3.6f,3.5f,4.4f,3.6f,3.6f,3.6f};
        // Places for background characters, best first. at: floor under the pelvis, yaw: degrees clockwise
        // from +z, seat: height of the seat above at, 0 for someone standing.
        internal struct RoomSpot
        {
            public Vector3 at; public float yaw,seat;
            public RoomSpot(float x,float y,float z,float yaw,float seat){at=new Vector3(x,y,z);this.yaw=yaw;this.seat=seat;}
        }
        static readonly RoomSpot[][] RoomSpots={
            // Knox Club
            new RoomSpot[]{
                new(1.22f,0.02f,4.35f,315f,0f),
                new(-1.72f,0.02f,4.05f,62f,0f),
                new(-4.02f,0f,3.3f,90f,0f),
                new(-2.58f,0f,4.96f,100f,0.79f),
                new(1.28f,0.02f,2.5f,285f,0f),
                new(4.57f,0f,4.95f,262f,0.46f)
            },
            // Corner Market
            new RoomSpot[]{
                new(1.36f,0f,4.45f,90f,0f),
                new(2.02f,0f,7.68f,180f,0f),
                new(-1.36f,0f,5.05f,270f,0f),
                new(-4.05f,0f,2.75f,270f,0f),
                new(3.72f,0f,7.62f,335f,0f),
                new(2.5f,0f,1.35f,205f,0f)
            },
            // Mercer Hall
            new RoomSpot[]{
                new(1.92f,0f,4.87f,0f,0.43f),
                new(-2.48f,0f,4.87f,0f,0.43f),
                new(3.04f,0f,3.89f,0f,0.43f),
                new(-2.48f,0f,2.91f,0f,0.43f),
                new(2.48f,0f,1.93f,0f,0.43f),
                new(3.22f,0f,0.82f,90f,0f)
            },
            // Motor Works
            new RoomSpot[]{
                new(2.49f,0f,6.736f,285f,0f),
                new(-1.72f,0f,6.82f,152f,0f),
                new(3.27f,0f,3.9f,250f,0f),
                new(-0.98f,0f,7.86f,0f,0f),
                new(-3.78f,0f,6.3f,105f,0f),
                new(-3.8f,0f,2.35f,65f,0f)
            },
            // Blue Room
            new RoomSpot[]{
                new(-3.2f,0f,4.16f,68f,0.43f),
                new(-3.98f,0f,8.05f,270f,0.51f),
                new(3.2f,0f,4.16f,292f,0.43f),
                new(-2.45f,0f,6.72f,165f,0.79f),
                new(-3.2f,0f,4.94f,112f,0.43f),
                new(3.52f,0f,1.75f,270f,0.43f)
            },
            // Print Works
            new RoomSpot[]{
                new(1.62f,0f,5.68f,5f,0f),
                new(1.98f,0f,4.6f,90f,0f),
                new(-1.95f,0f,7.64f,180f,0f),
                new(3.55f,0f,4.05f,270f,0f),
                new(-2.75f,0f,3.75f,0f,0f),
                new(3.86f,0f,2.2f,90f,0f)
            },
        };
    }
}
