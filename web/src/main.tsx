import { createRoot } from "react-dom/client"
import "./index.css"
import App from "./App"
import { applyStoredTheme } from "./theme/ThemeProvider"

applyStoredTheme()

createRoot(document.getElementById("root")!).render(<App />)
