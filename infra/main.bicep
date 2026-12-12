// Runs the mock on Azure Container Apps (Consumption): scales to zero when idle, so light use stays
// within the monthly free grant. One replica at most: authorization codes live in memory.

@description('Name of the container app. The environment gets this name plus "-env".')
param name string = 'belgian-oidc-mock'

@description('Azure region.')
param location string = resourceGroup().location

@description('Container image, for example ghcr.io/duraware/belgian-oidc-mock:latest.')
param image string

@secure()
@description('Clients as a JSON array: [{"clientId":"my-app","clientSecret":"…","redirectUris":["https://my-app.example/signin-oidc"]}].')
param clientsJson string

@secure()
@description('RSA private key (PEM) that signs tokens. Keep it the same between deployments so tokens and cached keys stay valid.')
param signingKeyPem string

resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${name}-env'
  location: location
  properties: {
    workloadProfiles: [
      {
        name: 'Consumption'
        workloadProfileType: 'Consumption'
      }
    ]
  }
}

resource app 'Microsoft.App/containerApps@2024-03-01' = {
  name: name
  location: location
  properties: {
    environmentId: environment.id
    workloadProfileName: 'Consumption'
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
        allowInsecure: false
      }
      secrets: [
        {
          name: 'signing-key'
          value: signingKeyPem
        }
        {
          name: 'clients'
          value: clientsJson
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'mock'
          image: image
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              name: 'Mock__Issuer'
              value: 'https://${name}.${environment.properties.defaultDomain}'
            }
            {
              name: 'Mock__SigningKeyPem'
              secretRef: 'signing-key'
            }
            {
              name: 'Mock__ClientsJson'
              secretRef: 'clients'
            }
          ]
          probes: [
            {
              type: 'Liveness'
              httpGet: {
                path: '/healthz'
                port: 8080
              }
            }
          ]
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 1
      }
    }
  }
}

output url string = 'https://${app.properties.configuration.ingress.fqdn}'
