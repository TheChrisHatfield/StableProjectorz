using System.Collections.Generic;
using UnityEngine;

namespace spz {

	//allows for many lock-owners. When none remain, it's considered "unlocked"
	public class LocksHashset : MonoBehaviour
	{
	    HashSet<object> lockers = new HashSet<object>();
	    public System.Action act_was0_now1;
	    public System.Action act_was1_now0;

	    public bool isLocked(){ return lockers.Count > 0; }

	    /// <summary>Drop Unity objects destroyed without Unlock (file-browser teardown, domain objects).</summary>
	    public void RemoveDestroyedUnityObjects() {
		    int prevCount = lockers.Count;
		    lockers.RemoveWhere(o => o is UnityEngine.Object u && u == null);
		    if (prevCount > 0 && lockers.Count == 0) { OnUnlocked(); act_was1_now0?.Invoke(); }
	    }

	    public void Lock(object requestor){
	        int prevCount = lockers.Count;
	        lockers.Add(requestor);
	        if(prevCount==0 && lockers.Count==1){ OnLocked();   act_was0_now1?.Invoke(); }
	    }
	    public void Unlock(object originalRequestor){
	        int prevCount = lockers.Count;
	        lockers.Remove(originalRequestor);
	        if(prevCount==1 && lockers.Count==0){ OnUnlocked(); act_was1_now0?.Invoke();}
	    }
    
	    protected virtual void OnLocked(){}
	    protected virtual void OnUnlocked(){}
	}




	public class LocksHashset_OBJ{ //a variant that doesn't inherit from monobehavior
  
	    #if UNITY_EDITOR
	    public HashSet<object> lockers_editorOnly => lockers;//used for visualization and debug.
	  #endif
	    HashSet<object> lockers = new HashSet<object>();
	    bool _keep_pretending_isLocked = false;

	    public System.Action<bool> onLockStatusChanged;//true: became locked   false: became unlocked


	    public void keep_pretending_isLocked(bool isPretend){

	        // Compare the effective locked state before and after. isLocked() reads the pretend flag, so it
	        // must not be consulted after the flag is cleared: that made "stopped pretending with no lockers"
	        // never fire, leaving RTs that should release still wanted.
	        bool wasLocked = lockers.Count > 0 || _keep_pretending_isLocked;
	        bool nowLocked = lockers.Count > 0 || isPretend;

	        _keep_pretending_isLocked = isPretend;

	        if(wasLocked == nowLocked){ return; }
	        onLockStatusChanged?.Invoke(nowLocked);
	    }
    
	    public bool isLocked(){ return lockers.Count>0 || _keep_pretending_isLocked; }

	    public void LockOrUnlock(object requestor, bool isLock){
	        if(isLock){ Lock(requestor); }
	        else{ Unlock(requestor); }
	    }

	    public void Lock(object requestor){
	        int prevCount = lockers.Count;
	        lockers.Add(requestor);
	        if(prevCount==0 && lockers.Count==1){ 
	            OnLocked();
	            // Already "locked" via keep_pretending (Force_KeepRenderingCameras) — avoid double want.
	            if (!_keep_pretending_isLocked)
	                onLockStatusChanged?.Invoke(true);
	        }
	    }
	    public void Unlock(object originalRequestor){
	        int prevCount = lockers.Count;
	        lockers.Remove(originalRequestor);
	        if(prevCount==1 && lockers.Count==0){ 
	            OnUnlocked();
	            // Critical: while Force_KeepRenderingCameras pretends locked, do NOT fire unlocked.
	            // Otherwise set_is_Want(false) destroys ContentCam/Depth RTs mid Klein Gen Art
	            // (style/depth capture Lock→Unlock under pretend).
	            if (!_keep_pretending_isLocked)
	                onLockStatusChanged?.Invoke(false);
	        }
	    }

	    public void Clear(){ lockers.Clear(); }

	    protected virtual void OnLocked(){}
	    protected virtual void OnUnlocked(){}
	}
}//end namespace
