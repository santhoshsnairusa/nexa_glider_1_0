#!/bin/bash
# Purpose: Legacy helper for pushing and seeding both database schemas.
# Warning: Uses --accept-data-loss and references the old project layout; review and obtain approval before use.
# ==========================================
# Nexa Platform - Database Schema & Seed Engine 
# ==========================================
# Run this script to completely synchronize and seed the merged Docker database.

set -e

echo "=========================================="
echo "🚀 Beginning Nexa Platform Data Provisioning"
echo "=========================================="
echo ""

# ------------------------------------------
# Phase 1: Identity & Authentication Module
# ------------------------------------------
echo "[1/4] Provisioning NexaAuth Identity Schema..."
cd nexa_auth

# Execute schema push natively over the Docker proxy
echo "  -> Pushing schema to nexa_auth container boundary..."
npx prisma db push --accept-data-loss

# Deploy seed metadata
echo "  -> Seeding root system data & initial authorizations..."
npx prisma db seed

cd ..

echo ""

# ------------------------------------------
# Phase 2: Application Manager Core Module
# ------------------------------------------
echo "[2/4] Provisioning Nexa Application Manager Schema..."
cd nexa_app_manager

# Execute schema push to second schema branch
echo "  -> Pushing schema to nexa_app_manager container boundary..."
npx prisma db push --accept-data-loss

# Deploy new Application Hub metadata
echo "  -> Seeding connected system applications map..."
npx prisma db seed

# Migrate internal legacy payloads onto SaaS explicitly dynamically generated schema dependencies
echo "  -> Executing Backfill Migrations bridging generic logic seamlessly onto strict Multi-Tenant definitions..."
npx tsx scripts/backfill-saas-data.ts

cd ..

echo ""
echo "=========================================="
echo "✅ Master Databases Fully Synthesized && Seeded!"
echo "=========================================="
