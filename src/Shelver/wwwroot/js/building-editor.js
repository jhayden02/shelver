// This makes the walls in the building editor draggable. Every position is in the building's
// shared coordinates, in whole millimeters, the same units as the floor's SVG view box. Each
// drag is saved when it ends; if the server refuses it, the wall goes back where it was.
(function () {
    "use strict";

    const svgNamespace = "http://www.w3.org/2000/svg";

    // Positions snap to a 6-inch grid, or to another wall's end or the floor's edge when one is
    // within this many screen pixels.
    const gridMm = 152.4;
    const snapPixels = 10;

    const editor = document.getElementById("building-editor");
    if (editor === null) {
        return;
    }
    const svg = editor.querySelector("svg.building");
    const moveWallUrl = editor.dataset.moveWallUrl;
    const message = document.getElementById("editor-message");
    const deleteForm = document.getElementById("delete-wall-form");
    const deleteButton = deleteForm.querySelector("button");
    const token = document.querySelector("input[name='__RequestVerificationToken']").value;
    const floorBox = svg.viewBox.baseVal;

    // The handles on the selected wall's ends are drawn last, so they are above everything.
    const handles = document.createElementNS(svgNamespace, "g");
    svg.appendChild(handles);

    let selectedWallId = null;
    let drag = null;

    function readWall(wallId) {
        const line = svg.querySelector(`.wall[data-wall-id='${wallId}']`);
        return {
            startX: Number(line.getAttribute("x1")),
            startY: Number(line.getAttribute("y1")),
            endX: Number(line.getAttribute("x2")),
            endY: Number(line.getAttribute("y2"))
        };
    }

    // This redraws the wall, its grab line, and its doors, which are drawn from the wall's
    // start along its direction.
    function writeWall(wallId, wall) {
        for (const line of svg.querySelectorAll(`.wall[data-wall-id='${wallId}'], .wall-grab[data-wall-id='${wallId}']`)) {
            line.setAttribute("x1", wall.startX);
            line.setAttribute("y1", wall.startY);
            line.setAttribute("x2", wall.endX);
            line.setAttribute("y2", wall.endY);
        }
        const angle = Math.atan2(wall.endY - wall.startY, wall.endX - wall.startX) * 180 / Math.PI;
        for (const door of svg.querySelectorAll(`.door[data-wall-id='${wallId}']`)) {
            door.setAttribute("transform", `translate(${wall.startX} ${wall.startY}) rotate(${angle})`);
        }
        if (wallId === selectedWallId) {
            drawHandles(wall);
        }
    }

    function drawHandles(wall) {
        handles.replaceChildren();
        for (const [end, x, y] of [["start", wall.startX, wall.startY], ["end", wall.endX, wall.endY]]) {
            // A line of no length with round caps draws as a dot of the stroke's width.
            const handle = document.createElementNS(svgNamespace, "line");
            handle.setAttribute("class", "wall-handle");
            handle.dataset.end = end;
            handle.setAttribute("x1", x);
            handle.setAttribute("y1", y);
            handle.setAttribute("x2", x);
            handle.setAttribute("y2", y);
            handles.appendChild(handle);
        }
    }

    function select(wallId) {
        selectedWallId = wallId;
        for (const line of svg.querySelectorAll(".wall")) {
            line.classList.toggle("selected", line.dataset.wallId === wallId);
        }
        deleteForm.elements.wallId.value = wallId ?? "";
        deleteButton.disabled = wallId === null;
        if (wallId === null) {
            handles.replaceChildren();
        } else {
            drawHandles(readWall(wallId));
        }
    }

    function toFloorPoint(event) {
        const point = new DOMPoint(event.clientX, event.clientY).matrixTransform(svg.getScreenCTM().inverse());
        return { x: point.x, y: point.y };
    }

    // These are the x or y coordinates a dragged wall can snap to: the floor's edges and the
    // ends of every other wall.
    function snapTargets(wallId, axis) {
        const targets = axis === "x" ? [floorBox.x, floorBox.x + floorBox.width] : [floorBox.y, floorBox.y + floorBox.height];
        for (const line of svg.querySelectorAll(".wall")) {
            if (line.dataset.wallId !== wallId) {
                const wall = readWall(line.dataset.wallId);
                targets.push(axis === "x" ? wall.startX : wall.startY, axis === "x" ? wall.endX : wall.endY);
            }
        }
        return targets;
    }

    // This returns the nearest target within reach, or null when none is.
    function nearestTarget(value, targets) {
        const reach = snapPixels / svg.getScreenCTM().a;
        let nearest = null;
        for (const target of targets) {
            if (Math.abs(target - value) <= reach && (nearest === null || Math.abs(target - value) < Math.abs(nearest - value))) {
                nearest = target;
            }
        }
        return nearest;
    }

    function snapToGrid(value) {
        return Math.round(Math.round(value / gridMm) * gridMm);
    }

    function clamp(value, minimum, maximum) {
        return Math.min(Math.max(value, minimum), maximum);
    }

    // A moved wall keeps its length and direction. On each axis, whichever end is nearer a
    // target snaps to it; otherwise the start snaps to the grid. The wall is kept on the floor.
    function moveWall(original, start, wallId) {
        const lengthX = original.endX - original.startX;
        const lengthY = original.endY - original.startY;
        const startX = snapAxis(start.x, lengthX, snapTargets(wallId, "x"));
        const startY = snapAxis(start.y, lengthY, snapTargets(wallId, "y"));
        const clampedX = clamp(startX, floorBox.x - Math.min(0, lengthX), floorBox.x + floorBox.width - Math.max(0, lengthX));
        const clampedY = clamp(startY, floorBox.y - Math.min(0, lengthY), floorBox.y + floorBox.height - Math.max(0, lengthY));
        return { startX: clampedX, startY: clampedY, endX: clampedX + lengthX, endY: clampedY + lengthY };
    }

    function snapAxis(start, length, targets) {
        const startTarget = nearestTarget(start, targets);
        const endTarget = nearestTarget(start + length, targets);
        if (endTarget !== null && (startTarget === null || Math.abs(endTarget - start - length) < Math.abs(startTarget - start))) {
            return endTarget - length;
        }
        return startTarget ?? snapToGrid(start);
    }

    // The dragged end moves while the other stays put. The wall turns horizontal or vertical,
    // whichever way the pointer is further from the fixed end.
    function resizeWall(original, end, point, wallId) {
        const fixedX = end === "start" ? original.endX : original.startX;
        const fixedY = end === "start" ? original.endY : original.startY;
        let x = fixedX;
        let y = fixedY;
        if (Math.abs(point.x - fixedX) >= Math.abs(point.y - fixedY)) {
            x = clamp(nearestTarget(point.x, snapTargets(wallId, "x")) ?? snapToGrid(point.x), floorBox.x, floorBox.x + floorBox.width);
        } else {
            y = clamp(nearestTarget(point.y, snapTargets(wallId, "y")) ?? snapToGrid(point.y), floorBox.y, floorBox.y + floorBox.height);
        }
        return end === "start" ? { startX: x, startY: y, endX: fixedX, endY: fixedY } : { startX: fixedX, startY: fixedY, endX: x, endY: y };
    }

    async function saveWall(wallId, wall, original) {
        const form = new FormData();
        form.append("__RequestVerificationToken", token);
        form.append("wallId", wallId);
        form.append("startX", wall.startX);
        form.append("startY", wall.startY);
        form.append("endX", wall.endX);
        form.append("endY", wall.endY);
        try {
            const response = await fetch(moveWallUrl, { method: "POST", body: form });
            if (response.ok) {
                message.textContent = "";
                return;
            }
            message.textContent = response.status === 400 ? await response.text() : "The wall could not be saved.";
        } catch {
            message.textContent = "The wall could not be saved. Check the connection and try again.";
        }
        writeWall(wallId, original);
    }

    svg.addEventListener("pointerdown", (event) => {
        const target = event.target;
        if (target.classList.contains("wall-handle")) {
            drag = { wallId: selectedWallId, end: target.dataset.end, original: readWall(selectedWallId) };
        } else if (target.classList.contains("wall-grab")) {
            select(target.dataset.wallId);
            const original = readWall(target.dataset.wallId);
            const point = toFloorPoint(event);
            drag = { wallId: target.dataset.wallId, end: null, original: original, grabX: point.x - original.startX, grabY: point.y - original.startY };
        } else {
            select(null);
            return;
        }
        event.preventDefault();
        svg.setPointerCapture(event.pointerId);
    });

    svg.addEventListener("pointermove", (event) => {
        if (drag === null) {
            return;
        }
        const point = toFloorPoint(event);
        const wall = drag.end === null ? moveWall(drag.original, { x: point.x - drag.grabX, y: point.y - drag.grabY }, drag.wallId) : resizeWall(drag.original, drag.end, point, drag.wallId);
        writeWall(drag.wallId, wall);
    });

    svg.addEventListener("pointerup", () => {
        if (drag === null) {
            return;
        }
        const finished = drag;
        drag = null;
        const wall = readWall(finished.wallId);
        if (wall.startX !== finished.original.startX || wall.startY !== finished.original.startY || wall.endX !== finished.original.endX || wall.endY !== finished.original.endY) {
            saveWall(finished.wallId, wall, finished.original);
        }
    });

    // A drag the browser cancels, such as when the window loses focus, is undone.
    svg.addEventListener("pointercancel", () => {
        if (drag !== null) {
            writeWall(drag.wallId, drag.original);
            drag = null;
        }
    });

    // Delete and Backspace both delete, since Mac keyboards label Backspace as Delete. Keys
    // typed into a field are left alone.
    document.addEventListener("keydown", (event) => {
        if ((event.key === "Delete" || event.key === "Backspace") && selectedWallId !== null && !event.target.closest("input, textarea, select")) {
            event.preventDefault();
            deleteForm.requestSubmit();
        }
    });
}());
