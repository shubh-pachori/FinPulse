#!/bin/bash
echo "Initializing LocalStack AWS Services..."

# Create SQS Queue
awslocal sqs create-queue --queue-name finpulse-portfolio-updates

# Create Secrets in Secrets Manager
awslocal secretsmanager create-secret \
    --name FinPulse/ApiKeys \
    --description "External API keys for FinPulse" \
    --secret-string '{"AlphaVantageApiKey":"demo","CoinGeckoApiKey":""}'

echo "LocalStack AWS Initialization Complete!"
