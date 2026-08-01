using UnityEditor;
using UnityEngine;

public static class DoorwayBuilder
{
    [MenuItem("Tools/Build Standard Doorway (No Door Visual)")]
    public static void BuildStandardDoorway()
    {
        GameObject parent = Selection.activeGameObject;

        if (parent == null)
        {
            Debug.LogError("Select a parent object in the Hierarchy first.");
            return;
        }

        // Standard values
        float openingWidth = 1.4f;
        float openingHeightAboveFloor = 3.0f;
        float fullWallWidth = 10.0f;
        float fullWallHeight = 4.25f;
        float wallThickness = 0.1f;
        float floorTopY = 0.125f;

        // Derived values
        float wallCenterY = fullWallHeight * 0.5f;
        float sideWidth = (fullWallWidth - openingWidth) * 0.5f;
        float halfOpeningWidth = openingWidth * 0.5f;
        float topPieceHeight = fullWallHeight - openingHeightAboveFloor - floorTopY;
        float topPieceCenterY = floorTopY + openingHeightAboveFloor + (topPieceHeight * 0.5f);

        // Root
        GameObject doorwayRoot = new GameObject("Doorway");
        Undo.RegisterCreatedObjectUndo(doorwayRoot, "Create Doorway");
        doorwayRoot.transform.SetParent(parent.transform, false);

        // Frame
        GameObject frame = new GameObject("Frame");
        Undo.RegisterCreatedObjectUndo(frame, "Create Frame");
        frame.transform.SetParent(doorwayRoot.transform, false);

        // Left wall
        GameObject wallLeft = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(wallLeft, "Create Wall_Left");
        wallLeft.name = "Wall_Left";
        wallLeft.transform.SetParent(frame.transform, false);
        wallLeft.transform.localPosition = new Vector3(0f, wallCenterY, halfOpeningWidth + (sideWidth * 0.5f));
        wallLeft.transform.localRotation = Quaternion.identity;
        wallLeft.transform.localScale = new Vector3(wallThickness, fullWallHeight, sideWidth);

        // Right wall
        GameObject wallRight = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(wallRight, "Create Wall_Right");
        wallRight.name = "Wall_Right";
        wallRight.transform.SetParent(frame.transform, false);
        wallRight.transform.localPosition = new Vector3(0f, wallCenterY, -(halfOpeningWidth + (sideWidth * 0.5f)));
        wallRight.transform.localRotation = Quaternion.identity;
        wallRight.transform.localScale = new Vector3(wallThickness, fullWallHeight, sideWidth);

        // Top wall
        GameObject wallTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(wallTop, "Create Wall_Top");
        wallTop.name = "Wall_Top";
        wallTop.transform.SetParent(frame.transform, false);
        wallTop.transform.localPosition = new Vector3(0f, topPieceCenterY, 0f);
        wallTop.transform.localRotation = Quaternion.identity;
        wallTop.transform.localScale = new Vector3(wallThickness, topPieceHeight, openingWidth);

        // Connection point - centered in doorway, at top of floor, facing outward
        GameObject connection = new GameObject("Connection");
        Undo.RegisterCreatedObjectUndo(connection, "Create Connection");
        connection.transform.SetParent(doorwayRoot.transform, false);
        connection.transform.localPosition = new Vector3(0f, floorTopY, 0f);
        connection.transform.localRotation = Quaternion.identity;

        // Door hinge - placed on left side of doorway by default
        GameObject doorHinge = new GameObject("DoorHinge");
        Undo.RegisterCreatedObjectUndo(doorHinge, "Create DoorHinge");
        doorHinge.transform.SetParent(doorwayRoot.transform, false);
        doorHinge.transform.localPosition = new Vector3(0f, floorTopY, -halfOpeningWidth);
        doorHinge.transform.localRotation = Quaternion.identity;

        // Optional debug root
        GameObject debug = new GameObject("Debug");
        Undo.RegisterCreatedObjectUndo(debug, "Create Debug");
        debug.transform.SetParent(doorwayRoot.transform, false);

        Selection.activeGameObject = doorwayRoot;

        Debug.Log("Created standard doorway with centered connection and door hinge under: " + parent.name);
    }
}