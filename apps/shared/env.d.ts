/// <reference types="vite/client" />
declare module '*.json' { const v: string[]; export default v }
interface ImportMetaEnv { readonly VITE_API_URL?: string }
