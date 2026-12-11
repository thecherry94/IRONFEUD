"""Harrow, heavy. For now the pipeline's block stand-in at today's proportions (stage 0: no design decisions)."""
from mechkit import blockout

MODEL = "Harrow"


def build(rig):
    blockout.build_blocks(rig)
