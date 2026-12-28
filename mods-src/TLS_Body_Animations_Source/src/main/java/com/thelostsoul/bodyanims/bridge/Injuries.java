package com.thelostsoul.bodyanims.bridge;

import com.thelostsoul.bodyanims.BodyPart;

/** Snapshot of a part-based health model, free of any third-party types. Ratios are 0..1. */
public record Injuries(float head, float body, float leftArm, float rightArm, float leftLeg, float rightLeg,
                       int pain, boolean critical, boolean unconscious) {
    public float ratio(BodyPart p) {
        return switch (p) {
            case HEAD -> head;
            case BODY -> body;
            case LEFT_ARM -> leftArm;
            case RIGHT_ARM -> rightArm;
            case LEFT_LEG -> leftLeg;
            case RIGHT_LEG -> rightLeg;
        };
    }
}
