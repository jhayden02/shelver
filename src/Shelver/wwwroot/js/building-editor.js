// This makes the walls and doors in the building editor interactive. Every position is in the
// floor's own coordinates, in whole millimeters, the same units as the floor's SVG view box.
// Drags are saved when they end; if the server refuses one, what moved goes back where it was.
// Other changes reload the page, which keeps the same wall or door selected.
(function () {
    "use strict";

    const svgNamespace = "http://www.w3.org/2000/svg";
    const selectionKey = "building-editor-selection";

    // Positions snap to a 6-inch grid, or to another wall's end or the floor's edge when one is
    // within this many screen pixels.
    const gridMm = 152.4;
    const snapPixels = 10;

    const editor = document.getElementById("building-editor");
    if (editor === null) {
        return;
    }
    const urls = editor.dataset;
    const svg = editor.querySelector("svg.building");
    const message = document.getElementById("editor-message");
    const wallActions = document.getElementById("wall-actions");
    const doorActions = document.getElementById("door-actions");
    const token = document.querySelector("input[name='__RequestVerificationToken']").value;
    const floorBox = svg.viewBox.baseVal;

    // The handles on the selected wall's ends are drawn last, so they are above everything.
    const handles = document.createElementNS(svgNamespace, "g");
    svg.appendChild(handles);

    // The selection is null, or a wall or door: { type: "wall" or "door", id }.
    let selection = null;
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

    function findDoor(doorId) {
        return svg.querySelector(`.door[data-door-id='${doorId}']`);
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
        if (selection !== null && selection.type === "wall" && selection.id === wallId) {
            drawHandles(wall);
        }
    }

    function writeDoorOffset(door, offset) {
        door.dataset.offset = offset;
        door.querySelector(".door-body").setAttribute("transform", `translate(${offset} 0)`);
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

    function select(type, id) {
        selection = type === null ? null : { type: type, id: id };
        for (const line of svg.querySelectorAll(".wall")) {
            line.classList.toggle("selected", type === "wall" && line.dataset.wallId === id);
        }
        for (const door of svg.querySelectorAll(".door")) {
            door.classList.toggle("selected", type === "door" && door.dataset.doorId === id);
        }
        wallActions.hidden = type !== "wall";
        doorActions.hidden = type !== "door";
        handles.replaceChildren();
        if (type === "wall") {
            drawHandles(readWall(id));
        }
        if (type === "door") {
            // A double door is hinged at both edges, so only a single door's hinge can move.
            const isDouble = findDoor(id).dataset.kind === "Double";
            doorActions.querySelector("[data-action='hinge']").disabled = isDouble;
            doorActions.querySelector("[data-action='kind']").textContent = isDouble ? "Make single" : "Make double";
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

    function wallLength(wall) {
        return Math.abs(wall.endX - wall.startX) + Math.abs(wall.endY - wall.startY);
    }

    // This is how far along its wall, from the wall's start, a point lies.
    function distanceAlongWall(wall, point) {
        return ((point.x - wall.startX) * (wall.endX - wall.startX) + (point.y - wall.startY) * (wall.endY - wall.startY)) / wallLength(wall);
    }

    // A dragged door slides along its wall, snapping to the grid measured from the wall's start,
    // and stays on the wall.
    function slideDoor(doorDrag, point) {
        const halfWidth = doorDrag.width / 2;
        return clamp(snapToGrid(distanceAlongWall(doorDrag.wall, point) - doorDrag.grabOffset), halfWidth, wallLength(doorDrag.wall) - halfWidth);
    }

    // This sends a change and returns true when it was saved. A refusal's reason, or a failure,
    // is shown beside the floor.
    async function send(url, fields) {
        const form = new FormData();
        form.append("__RequestVerificationToken", token);
        for (const [name, value] of Object.entries(fields)) {
            form.append(name, value);
        }
        try {
            const response = await fetch(url, { method: "POST", body: form });
            if (response.ok) {
                message.textContent = "";
                return true;
            }
            message.textContent = response.status === 400 ? await response.text() : "The change could not be saved.";
        } catch {
            message.textContent = "The change could not be saved. Check the connection and try again.";
        }
        return false;
    }

    // The page is reloaded to draw the change, with the given wall or door selected again.
    function reloadSelecting(type, id) {
        sessionStorage.setItem(selectionKey, JSON.stringify(type === null ? null : { type: type, id: id }));
        location.reload();
    }

    async function runAction(action) {
        if (selection === null) {
            return;
        }
        const id = selection.id;
        if (selection.type === "wall") {
            if (action === "add-door" && await send(urls.addDoorUrl, { wallId: id })) {
                reloadSelecting("wall", id);
            } else if (action === "delete" && await send(urls.deleteWallUrl, { wallId: id })) {
                reloadSelecting(null, null);
            }
        } else if (action === "delete") {
            if (await send(urls.deleteDoorUrl, { doorId: id })) {
                reloadSelecting(null, null);
            }
        } else if (await send(urls.changeDoorUrl, { doorId: id, change: action })) {
            reloadSelecting("door", id);
        }
    }

    for (const button of document.querySelectorAll("#wall-actions [data-action], #door-actions [data-action]")) {
        button.addEventListener("click", () => runAction(button.dataset.action));
    }

    svg.addEventListener("pointerdown", (event) => {
        const target = event.target;
        const door = target.closest(".door");
        const point = toFloorPoint(event);
        if (target.classList.contains("wall-handle")) {
            drag = { type: "wall", wallId: selection.id, end: target.dataset.end, original: readWall(selection.id) };
        } else if (door !== null) {
            select("door", door.dataset.doorId);
            const wall = readWall(door.dataset.wallId);
            const offset = Number(door.dataset.offset);
            drag = { type: "door", door: door, wall: wall, width: Number(door.dataset.width), original: offset, grabOffset: distanceAlongWall(wall, point) - offset };
        } else if (target.classList.contains("wall-grab")) {
            select("wall", target.dataset.wallId);
            const original = readWall(target.dataset.wallId);
            drag = { type: "wall", wallId: target.dataset.wallId, end: null, original: original, grabX: point.x - original.startX, grabY: point.y - original.startY };
        } else {
            select(null, null);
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
        if (drag.type === "door") {
            writeDoorOffset(drag.door, slideDoor(drag, point));
        } else if (drag.end === null) {
            writeWall(drag.wallId, moveWall(drag.original, { x: point.x - drag.grabX, y: point.y - drag.grabY }, drag.wallId));
        } else {
            writeWall(drag.wallId, resizeWall(drag.original, drag.end, point, drag.wallId));
        }
    });

    svg.addEventListener("pointerup", async () => {
        if (drag === null) {
            return;
        }
        const finished = drag;
        drag = null;
        if (finished.type === "door") {
            const offset = Number(finished.door.dataset.offset);
            if (offset !== finished.original && !await send(urls.moveDoorUrl, { doorId: finished.door.dataset.doorId, offsetMm: offset })) {
                writeDoorOffset(finished.door, finished.original);
            }
            return;
        }
        const wall = readWall(finished.wallId);
        const original = finished.original;
        const moved = wall.startX !== original.startX || wall.startY !== original.startY || wall.endX !== original.endX || wall.endY !== original.endY;
        if (moved && !await send(urls.moveWallUrl, { wallId: finished.wallId, startX: wall.startX, startY: wall.startY, endX: wall.endX, endY: wall.endY })) {
            writeWall(finished.wallId, original);
        }
    });

    // A drag the browser cancels, such as when the window loses focus, is undone.
    svg.addEventListener("pointercancel", () => {
        if (drag === null) {
            return;
        }
        if (drag.type === "door") {
            writeDoorOffset(drag.door, drag.original);
        } else {
            writeWall(drag.wallId, drag.original);
        }
        drag = null;
    });

    // Delete and Backspace both delete, since Mac keyboards label Backspace as Delete. Keys
    // typed into a field are left alone.
    document.addEventListener("keydown", (event) => {
        if ((event.key === "Delete" || event.key === "Backspace") && selection !== null && !event.target.closest("input, textarea, select")) {
            event.preventDefault();
            runAction("delete");
        }
    });

    // After a reload, the wall or door that was selected is selected again if it still exists.
    const saved = JSON.parse(sessionStorage.getItem(selectionKey));
    sessionStorage.removeItem(selectionKey);
    if (saved !== null && svg.querySelector(`[data-${saved.type}-id='${saved.id}']`) !== null) {
        select(saved.type, saved.id);
    }
}());
